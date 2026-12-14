using Microsoft.EntityFrameworkCore;
using SabzETech.Data;
using SabzETech.DTOs;
using SabzETech.Models;
using System.Text;
using System.Text.Json;

namespace SabzETech.Services;

public class ImageAnalysisService : IImageAnalysisService
{
    private readonly ApplicationDbContext _context;
    private readonly HttpClient _httpClient;
    private readonly IWebHostEnvironment _env;
    private readonly string _apiKey;
    private readonly string _configuredModel;

    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private sealed record EnrichedVisionResult(
        string DetectedDisease,
        double ConfidenceScore,
        string CommonName,
        string ScientificName,
        string CultivarOrVariety,
        string PlantFamily,
        string NativeHabitatAndCare,
        string Recommendation,
        string TrajectoryForecast,
        string ExpertVerificationDisclaimer);

    public ImageAnalysisService(
        ApplicationDbContext context,
        HttpClient httpClient,
        IConfiguration configuration,
        IWebHostEnvironment env)
    {
        _context = context;
        _httpClient = httpClient;
        _env = env;
        _apiKey = configuration["Gemini:ApiKey"]
            ?? throw new InvalidOperationException("Gemini:ApiKey is missing from configuration or User Secrets.");
        _configuredModel = configuration["Gemini:Model"] ?? "gemini-4-hydrogen";
    }

    public async Task<ImageAnalysisResponseDTO> AnalyzeLeafImageAsync(long monitoringStationId, IFormFile image)
    {
        if (image == null || image.Length == 0)
            throw new ArgumentException("An image file is required.");

        if (image.Length > MaxFileSizeBytes)
            throw new ArgumentException("Image size must not exceed 10 MB.");

        var extension = Path.GetExtension(image.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            throw new ArgumentException("Unsupported image format. Allowed formats: .jpg, .jpeg, .png, .webp.");

        var stationExists = await _context.MonitoringStations
            .AnyAsync(s => s.Id == monitoringStationId);
        if (!stationExists)
            throw new KeyNotFoundException($"MonitoringStation with ID {monitoringStationId} was not found.");

        // 1. Save image to wwwroot/uploads/
        var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        var uploadsFolder = Path.Combine(webRoot, "uploads");
        Directory.CreateDirectory(uploadsFolder);

        var fileName = $"{Guid.NewGuid()}{extension}";
        var fullFilePath = Path.Combine(uploadsFolder, fileName);

        byte[] imageBytes;
        using (var memoryStream = new MemoryStream())
        {
            await image.CopyToAsync(memoryStream);
            imageBytes = memoryStream.ToArray();
        }
        await File.WriteAllBytesAsync(fullFilePath, imageBytes);

        var imageUrl = $"/uploads/{fileName}";
        var base64Image = Convert.ToBase64String(imageBytes);
        var mimeType = extension switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };

        // 2. Fetch latest ESP32 sensor reading via Device -> MonitoringStationId
        var latestReading = await _context.SensorReadings
            .Include(r => r.Device)
            .Where(r => r.Device.MonitoringStationId == monitoringStationId)
            .OrderByDescending(r => r.Timestamp)
            .FirstOrDefaultAsync();

        var sensorContext = latestReading is null
            ? "No recent live telemetry available for this station."
            : $"SoilMoisture={latestReading.SoilMoisture}%, AirTemperature={latestReading.AirTemperature}°C, AirHumidity={latestReading.AirHumidity}%, SoilPH={latestReading.PHlevel}, LightIntensity={latestReading.LightIntensity} lux (recorded {latestReading.Timestamp:u})";

        // 3. Call Gemini / Gemma 4 multimodal vision API with retry + model fallback
        var visionResult = await CallGeminiVisionAsync(base64Image, mimeType, sensorContext);

        // Serialize full structured diagnosis into Recommendation column (zero DB schema migration needed)
        var serializedPayload = JsonSerializer.Serialize(visionResult);

        // 4. Persist ImageAnalysis record to SQL Server
        var analysis = new ImageAnalysis
        {
            MonitoringStationId = monitoringStationId,
            ImageUrl = imageUrl,
            DetectedDisease = visionResult.DetectedDisease,
            ConfidenceScore = visionResult.ConfidenceScore,
            Recommendation = serializedPayload,
            AnalyzedAt = DateTime.UtcNow
        };

        _context.ImageAnalysis.Add(analysis);

        // 5. Automatically trigger a DiseaseDetection alert if a plant disease is detected
        bool isHealthyOrNonPlant =
            visionResult.DetectedDisease.Equals("Healthy", StringComparison.OrdinalIgnoreCase) ||
            visionResult.DetectedDisease.Equals("Not a Plant", StringComparison.OrdinalIgnoreCase);

        bool alertTriggered = false;
        if (!isHealthyOrNonPlant)
        {
            var plantLabel = string.IsNullOrWhiteSpace(visionResult.CommonName)
                ? "Plant"
                : visionResult.CommonName;

            var alert = new Alert
            {
                MonitoringStationId = monitoringStationId,
                Type = "DiseaseDetection",
                Message = $"{plantLabel}: {visionResult.DetectedDisease} detected ({visionResult.ConfidenceScore:P0} confidence). {visionResult.Recommendation}",
                Severity = visionResult.ConfidenceScore >= 0.80 ? "High" : "Medium",
                IsResolved = false,
                CreatedAt = DateTime.UtcNow
            };
            _context.Alerts.Add(alert);
            alertTriggered = true;
        }

        await _context.SaveChangesAsync();

        return MapToDto(analysis, visionResult, alertTriggered);
    }

    public async Task<IEnumerable<ImageAnalysisResponseDTO>> GetStationHistoryAsync(long monitoringStationId)
    {
        var records = await _context.ImageAnalysis
            .Where(a => a.MonitoringStationId == monitoringStationId)
            .OrderByDescending(a => a.AnalyzedAt)
            .ToListAsync();

        return records.Select(a =>
        {
            var unpacked = TryUnpackStoredResult(a);
            bool alertTriggered =
                !a.DetectedDisease.Equals("Healthy", StringComparison.OrdinalIgnoreCase) &&
                !a.DetectedDisease.Equals("Not a Plant", StringComparison.OrdinalIgnoreCase);

            return MapToDto(a, unpacked, alertTriggered);
        });
    }

    private static ImageAnalysisResponseDTO MapToDto(
        ImageAnalysis entity,
        EnrichedVisionResult details,
        bool alertTriggered) => new()
        {
            Id = entity.Id,
            MonitoringStationId = entity.MonitoringStationId,
            ImageUrl = entity.ImageUrl,
            DetectedDisease = entity.DetectedDisease,
            ConfidenceScore = entity.ConfidenceScore,
            CommonName = details.CommonName,
            ScientificName = details.ScientificName,
            CultivarOrVariety = details.CultivarOrVariety,
            PlantFamily = details.PlantFamily,
            NativeHabitatAndCare = details.NativeHabitatAndCare,
            TrajectoryForecast = details.TrajectoryForecast,
            ExpertVerificationDisclaimer = details.ExpertVerificationDisclaimer,
            Recommendation = details.Recommendation,
            AnalyzedAt = entity.AnalyzedAt,
            AlertTriggered = alertTriggered
        };

    private static EnrichedVisionResult TryUnpackStoredResult(ImageAnalysis entity)
    {
        if (!string.IsNullOrWhiteSpace(entity.Recommendation) &&
            entity.Recommendation.TrimStart().StartsWith('{'))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<EnrichedVisionResult>(entity.Recommendation);
                if (parsed is not null)
                    return parsed;
            }
            catch
            {
                // Fall back to legacy plain-text recommendation below
            }
        }

        return new EnrichedVisionResult(
            entity.DetectedDisease,
            entity.ConfidenceScore,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            entity.Recommendation,
            string.Empty,
            string.Empty);
    }

    private async Task<EnrichedVisionResult> CallGeminiVisionAsync(
        string base64Image,
        string mimeType,
        string sensorContext)
    {
        var prompt =
            "You are an expert botanist, agronomist, and plant pathologist for SabzETech. " +
            "Analyze the uploaded plant photo and fuse it with the live ESP32 field sensor telemetry below:\n" +
            $"Live Telemetry: {sensorContext}\n\n" +
            "Rules:\n" +
            "1. Identify the plant taxonomy: commonName (e.g., \"Golden Pothos / Money Plant\"), scientificName (e.g., \"Epipremnum aureum\"), cultivarOrVariety (specific breed/cultivar if visible, or \"Standard Variety\"), plantFamily (e.g., \"Araceae\"), and nativeHabitatAndCare (where this plant is commonly found globally/regionally and its ideal soil moisture, light lux, and temperature ranges).\n" +
            "2. If the image is not a plant or leaf, set detectedDisease to \"Not a Plant\", confidenceScore to 0.0, leave botanical fields as \"N/A\", and explain in recommendation.\n" +
            "3. If the leaf appears healthy, set detectedDisease to \"Healthy\" and give preventive care tailored to the live telemetry.\n" +
            "4. If diseased or stressed, name the exact condition (e.g., \"Overwatering / Root Oxygen Stress\", \"Early Fungal Leaf Spot\", \"Powdery Mildew\") and give a practical treatment plan tailored to the live moisture, light, temperature, and humidity readings.\n" +
            "5. In trajectoryForecast, provide a clear time-based projection (in days or hours) explaining what will happen to this specific plant species if the current soil moisture, light intensity, and temperature remain unchanged.\n" +
            "6. In expertVerificationDisclaimer, include a concise advisory note stating that AI visual pathology is a preliminary screening tool and should be verified with a local agronomist, plant nursery specialist, or agricultural extension officer before applying chemical treatments.\n\n" +
            "Respond ONLY with valid raw JSON in this exact format (no markdown fences):\n" +
            "{\"detectedDisease\":\"...\",\"confidenceScore\":0.95,\"commonName\":\"...\",\"scientificName\":\"...\",\"cultivarOrVariety\":\"...\",\"plantFamily\":\"...\",\"nativeHabitatAndCare\":\"...\",\"recommendation\":\"...\",\"trajectoryForecast\":\"...\",\"expertVerificationDisclaimer\":\"...\"}";

        var responseSchema = new
        {
            type = "OBJECT",
            properties = new
            {
                detectedDisease = new { type = "STRING" },
                confidenceScore = new { type = "NUMBER" },
                commonName = new { type = "STRING" },
                scientificName = new { type = "STRING" },
                cultivarOrVariety = new { type = "STRING" },
                plantFamily = new { type = "STRING" },
                nativeHabitatAndCare = new { type = "STRING" },
                recommendation = new { type = "STRING" },
                trajectoryForecast = new { type = "STRING" },
                expertVerificationDisclaimer = new { type = "STRING" }
            },
            required = new[]
            {
                "detectedDisease",
                "confidenceScore",
                "commonName",
                "scientificName",
                "cultivarOrVariety",
                "plantFamily",
                "nativeHabitatAndCare",
                "recommendation",
                "trajectoryForecast",
                "expertVerificationDisclaimer"
            }
        };

        var contents = new[]
        {
            new
            {
                parts = new object[]
                {
                    new { text = prompt },
                    new
                    {
                        inline_data = new
                        {
                            mime_type = mimeType,
                            data = base64Image
                        }
                    }
                }
            }
        };

        string[] models = new[]
        {
            _configuredModel,
            "gemini-2.5-flash",
            "gemini-3.5-flash-lite",
            "gemma-4-31b-it",
            "gemma-4-26b-a4b-it"
        }
        .Distinct()
        .ToArray();

        var errors = new List<string>();

        foreach (var model in models)
        {
            object payload = model == "gemini-4-hydrogen"
                ? new
                {
                    contents,
                    generationConfig = new
                    {
                        thinkingConfig = new { thinkingLevel = "LOW" },
                        maxOutputTokens = 2048,
                        responseMimeType = "application/json",
                        responseSchema
                    }
                }
                : model.StartsWith("gemini-")
                    ? new
                    {
                        contents,
                        generationConfig = new
                        {
                            maxOutputTokens = 2048,
                            responseMimeType = "application/json",
                            responseSchema
                        }
                    }
                    : new
                    {
                        contents,
                        generationConfig = new
                        {
                            temperature = 0.2,
                            maxOutputTokens = 2048
                        }
                    };

            var requestJson = JsonSerializer.Serialize(payload);
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";

            for (int attempt = 1; attempt <= 2; attempt++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, url);
                request.Headers.Add("x-goog-api-key", _apiKey);
                request.Content = new StringContent(requestJson, Encoding.UTF8, "application/json");

                using var response = await _httpClient.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    int code = (int)response.StatusCode;
                    errors.Add($"{model} (attempt {attempt}): HTTP {code}");

                    if ((code == 503 || code == 429) && attempt < 2)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(2));
                        continue;
                    }

                    if (code == 503 || code == 429 || code == 400 || code == 404)
                        break;

                    throw new HttpRequestException($"Gemini API error ({code}) on {model}: {body}");
                }

                // Parse inside the loop so empty/non-JSON 200 responses also trigger fallback
                using var doc = JsonDocument.Parse(body);
                if (!doc.RootElement.TryGetProperty("candidates", out var candidates) ||
                    candidates.GetArrayLength() == 0 ||
                    !candidates[0].TryGetProperty("content", out var content) ||
                    !content.TryGetProperty("parts", out var parts))
                {
                    errors.Add($"{model} (attempt {attempt}): Empty candidates/parts");
                    break;
                }

                string rawText = string.Empty;
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("thought", out var isThought) && isThought.GetBoolean())
                        continue;

                    if (part.TryGetProperty("text", out var textElem))
                        rawText += textElem.GetString();
                }

                var startIdx = rawText.IndexOf('{');
                var endIdx = rawText.LastIndexOf('}');
                if (startIdx < 0 || endIdx <= startIdx)
                {
                    errors.Add($"{model} (attempt {attempt}): Non-JSON output ({rawText.Trim()})");
                    break;
                }

                var jsonText = rawText[startIdx..(endIdx + 1)];
                using var resultDoc = JsonDocument.Parse(jsonText);
                var root = resultDoc.RootElement;

                string GetStr(string name, string fallback = "")
                {
                    foreach (var prop in root.EnumerateObject())
                    {
                        if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                            return prop.Value.GetString() ?? fallback;
                    }
                    return fallback;
                }

                double confidence = 0.0;
                foreach (var prop in root.EnumerateObject())
                {
                    if (prop.Name.Equals("confidenceScore", StringComparison.OrdinalIgnoreCase))
                    {
                        confidence = prop.Value.ValueKind == JsonValueKind.Number
                            ? prop.Value.GetDouble()
                            : double.TryParse(prop.Value.GetString(), out var parsed) ? parsed : 0.0;
                    }
                }

                return new EnrichedVisionResult(
                    DetectedDisease: GetStr("detectedDisease", "Unknown"),
                    ConfidenceScore: confidence,
                    CommonName: GetStr("commonName", "Unknown Plant"),
                    ScientificName: GetStr("scientificName", "Unknown Species"),
                    CultivarOrVariety: GetStr("cultivarOrVariety", "Standard Variety"),
                    PlantFamily: GetStr("plantFamily", "Unknown Family"),
                    NativeHabitatAndCare: GetStr("nativeHabitatAndCare", "No habitat profile returned."),
                    Recommendation: GetStr("recommendation", "No recommendation provided."),
                    TrajectoryForecast: GetStr("trajectoryForecast", "No trajectory forecast provided."),
                    ExpertVerificationDisclaimer: GetStr(
                        "expertVerificationDisclaimer",
                        "Preliminary AI screening only. Please verify suspected plant diseases with a local agronomist or plant specialist before applying chemical treatments.")
                );
            }
        }

        throw new HttpRequestException($"All vision models failed: {string.Join("; ", errors)}");
    }
}