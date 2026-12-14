using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using SabzETech.Data;

namespace SabzETech.Controllers
{
    public class BandRange
    {
        [JsonPropertyName("min")] public double Min { get; set; }
        [JsonPropertyName("max")] public double Max { get; set; }
    }

    public class MetricThresholdSpec
    {
        [JsonPropertyName("optimal")] public BandRange Optimal { get; set; } = new();
        [JsonPropertyName("warning")] public BandRange Warning { get; set; } = new();
        [JsonPropertyName("critical")] public BandRange Critical { get; set; } = new();
    }

    public class PlantThresholdsPayload
    {
        [JsonPropertyName("soilMoisture")] public MetricThresholdSpec SoilMoisture { get; set; } = new();
        [JsonPropertyName("lightIntensity")] public MetricThresholdSpec LightIntensity { get; set; } = new();
        [JsonPropertyName("airTemperature")] public MetricThresholdSpec AirTemperature { get; set; } = new();
        [JsonPropertyName("airHumidity")] public MetricThresholdSpec AirHumidity { get; set; } = new();
    }

    public class AiLeafAnalysisDto
    {
        [JsonPropertyName("commonName")] public string CommonName { get; set; } = "Unknown Plant";
        [JsonPropertyName("scientificName")] public string ScientificName { get; set; } = "";
        [JsonPropertyName("plantFamily")] public string PlantFamily { get; set; } = "";
        [JsonPropertyName("cultivarOrVariety")] public string CultivarOrVariety { get; set; } = "";
        [JsonPropertyName("nativeHabitatAndCare")] public string NativeHabitatAndCare { get; set; } = "";
        [JsonPropertyName("detectedDisease")] public string DetectedDisease { get; set; } = "";
        [JsonPropertyName("confidenceScore")] public double ConfidenceScore { get; set; } = 0.88;
        [JsonPropertyName("recommendation")] public string Recommendation { get; set; } = "";
        [JsonPropertyName("trajectoryForecast")] public string TrajectoryForecast { get; set; } = "";
        [JsonPropertyName("thresholds")] public PlantThresholdsPayload Thresholds { get; set; } = new();
    }

    public class ActivePlantState
    {
        public string DeviceCode { get; set; } = "ESP32-FIELD-01";
        public string CommonName { get; set; } = "Awaiting AI Leaf Scan";
        public string ScientificName { get; set; } = "";
        public string PlantFamily { get; set; } = "";
        public string CultivarOrVariety { get; set; } = "";
        public string NativeHabitatAndCare { get; set; } = "";
        public string Source { get; set; } = "SystemBaseline";
        public PlantThresholdsPayload Thresholds { get; set; } = new();
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public class LiveTelemetrySnapshot
    {
        public bool Included { get; set; }
        public string? ReadingId { get; set; }
        public double? SoilMoisture { get; set; }
        public double? LightIntensity { get; set; }
        public double? AirTemperature { get; set; }
        public double? AirHumidity { get; set; }
    }

    public class LeafUploadRequest
    {
        public IFormFile? File { get; set; }
        public IFormFile? Image { get; set; }
        public int? StationId { get; set; }
        public int? MonitoringStationId { get; set; }
        public string? DeviceCode { get; set; }
        public bool? IncludeLiveReadings { get; set; }
        public string? ReadingId { get; set; }
        public double? CurrentSoilMoisture { get; set; }
        public double? CurrentLightIntensity { get; set; }
        public double? CurrentAirTemperature { get; set; }
        public double? CurrentAirHumidity { get; set; }
    }

    [ApiController]
    [Route("api/[controller]")]
    public class ImageAnalysisController : ControllerBase
    {
        private static readonly string[] DefaultFreeModels =
        [
            "gemini-4-hydrogen",
            "gemini-3.8-flash",
            "gemini-3.6-flash",
            "gemini-3.5-flash-lite",
            "gemini-3.1-flash-lite"
        ];

        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private static readonly ConcurrentDictionary<string, ActivePlantState> ActiveByDevice = new();
        private static long _scanSequence = 1000;

        public ImageAnalysisController(
            ApplicationDbContext context,
            IConfiguration config,
            IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _config = config;
            _httpClientFactory = httpClientFactory;
        }

        [HttpGet("active")]
        public IActionResult GetActive([FromQuery] string? deviceCode = "ESP32-FIELD-01")
        {
            var state = GetOrCreateActive(deviceCode ?? "ESP32-FIELD-01");
            return Ok(state);
        }

        [HttpPost("analyze")]
        public async Task<IActionResult> Analyze([FromForm] LeafUploadRequest request)
        {
            var uploaded = request.File ?? request.Image;
            if (uploaded == null || uploaded.Length == 0)
            {
                return BadRequest(new { message = "Please upload a leaf image via 'file' or 'image'." });
            }

            var resolvedDevice = string.IsNullOrWhiteSpace(request.DeviceCode)
                ? "ESP32-FIELD-01"
                : request.DeviceCode.Trim();
            var resolvedStation = request.StationId ?? request.MonitoringStationId ?? 1;

            var apiKey = _config["Gemini:ApiKey"]
                ?? _config["GEMINI_API_KEY"]
                ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return StatusCode(500, new
                {
                    message = "Gemini API key is not configured. Set Gemini:ApiKey in appsettings/user-secrets or GEMINI_API_KEY."
                });
            }

            bool hasReadings = request.CurrentSoilMoisture.HasValue
                || request.CurrentLightIntensity.HasValue
                || request.CurrentAirTemperature.HasValue
                || request.CurrentAirHumidity.HasValue;

            var snapshot = new LiveTelemetrySnapshot
            {
                Included = (request.IncludeLiveReadings ?? true) && hasReadings,
                ReadingId = request.ReadingId,
                SoilMoisture = request.CurrentSoilMoisture,
                LightIntensity = request.CurrentLightIntensity,
                AirTemperature = request.CurrentAirTemperature,
                AirHumidity = request.CurrentAirHumidity
            };

            byte[] imageBytes;
            await using (var ms = new MemoryStream())
            {
                await uploaded.CopyToAsync(ms);
                imageBytes = ms.ToArray();
            }

            var mimeType = string.IsNullOrWhiteSpace(uploaded.ContentType)
                ? "image/jpeg"
                : uploaded.ContentType;

            var requestPayload = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new object[]
                        {
                            new { text = BuildAiPrompt(snapshot, resolvedDevice) },
                            new
                            {
                                inline_data = new
                                {
                                    mime_type = mimeType,
                                    data = Convert.ToBase64String(imageBytes)
                                }
                            }
                        }
                    }
                },
                generationConfig = new
                {
                    responseMimeType = "application/json",
                    maxOutputTokens = 4096,
                    temperature = 0.2
                }
            };

            var serializedBody = JsonSerializer.Serialize(requestPayload);
            var modelsToTry = GetConfiguredModels();

            bool succeeded = false;
            int finalStatus = 503;
            string finalBody = "";
            string usedModel = modelsToTry[0];

            foreach (var model in modelsToTry)
            {
                var attemptResult = await SendWithRetryAsync(
                    apiKey,
                    model,
                    serializedBody,
                    maxRetries: 1);

                finalStatus = attemptResult.StatusCode;
                finalBody = attemptResult.ResponseBody;
                usedModel = model;

                if (attemptResult.Success)
                {
                    succeeded = true;
                    break;
                }
            }

            if (!succeeded)
            {
                return StatusCode(finalStatus, new
                {
                    message = "All configured Gemini models failed or are currently unavailable.",
                    triedModels = modelsToTry,
                    details = finalBody
                });
            }

            var aiDto = ParseGeminiResponse(finalBody);
            var active = SaveDetectedPlant(resolvedDevice, aiDto, usedModel);

            var normalizedConfidence = aiDto.ConfidenceScore > 1.0
                ? Math.Clamp(aiDto.ConfidenceScore / 100.0, 0.0, 1.0)
                : Math.Clamp(aiDto.ConfidenceScore, 0.0, 1.0);

            var scanId = Interlocked.Increment(ref _scanSequence);

            return Ok(new
            {
                id = scanId,
                scanId,
                stationId = resolvedStation,
                deviceCode = resolvedDevice,
                modelUsed = usedModel,
                liveReadingsIncluded = snapshot.Included,
                liveReadingsUsed = snapshot.Included ? snapshot : null,
                commonName = active.CommonName,
                scientificName = active.ScientificName,
                plantFamily = active.PlantFamily,
                cultivarOrVariety = active.CultivarOrVariety,
                nativeHabitatAndCare = active.NativeHabitatAndCare,
                detectedDisease = aiDto.DetectedDisease,
                confidenceScore = normalizedConfidence,
                recommendation = aiDto.Recommendation,
                trajectoryForecast = aiDto.TrajectoryForecast,
                thresholds = active.Thresholds,
                activePlant = active
            });
        }

        private string[] GetConfiguredModels()
        {
            var configuredList = _config.GetSection("Gemini:Models")
                .GetChildren()
                .Select(c => c.Value?.Trim())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (configuredList.Length > 0)
            {
                return configuredList!;
            }

            var singleModel = _config["Gemini:Model"]?.Trim();
            if (!string.IsNullOrWhiteSpace(singleModel))
            {
                return new[] { singleModel }
                    .Concat(DefaultFreeModels)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }

            return DefaultFreeModels;
        }

        private async Task<(bool Success, int StatusCode, string ResponseBody)> SendWithRetryAsync(
            string apiKey,
            string model,
            string serializedPayload,
            int maxRetries)
        {
            var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={Uri.EscapeDataString(apiKey)}";
            var client = _httpClientFactory.CreateClient();

            int lastStatus = 503;
            string lastBody = "";

            for (int attempt = 0; attempt <= maxRetries; attempt++)
            {
                using var content = new StringContent(serializedPayload, Encoding.UTF8, "application/json");
                using var response = await client.PostAsync(endpoint, content);
                lastStatus = (int)response.StatusCode;
                lastBody = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    return (true, lastStatus, lastBody);
                }

                bool isTransient = response.StatusCode == HttpStatusCode.ServiceUnavailable ||
                                   response.StatusCode == (HttpStatusCode)429 ||
                                   response.StatusCode == HttpStatusCode.InternalServerError ||
                                   response.StatusCode == HttpStatusCode.BadGateway ||
                                   response.StatusCode == HttpStatusCode.GatewayTimeout;

                if (!isTransient || attempt == maxRetries)
                {
                    break;
                }

                int delayMs = 600 + Random.Shared.Next(150, 350);
                await Task.Delay(delayMs);
            }

            return (false, lastStatus, lastBody);
        }

        private static AiLeafAnalysisDto ParseGeminiResponse(string rawJson)
        {
            using var doc = JsonDocument.Parse(rawJson);
            var candidate = doc.RootElement.GetProperty("candidates")[0];
            var text = candidate
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            if (string.IsNullOrWhiteSpace(text))
            {
                return new AiLeafAnalysisDto
                {
                    CommonName = "Unidentified Plant",
                    DetectedDisease = "Empty model response",
                    ConfidenceScore = 0.0,
                    Thresholds = DefaultThresholds()
                };
            }

            var cleaned = StripMarkdownFences(text);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

            AiLeafAnalysisDto parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<AiLeafAnalysisDto>(cleaned, options)
                    ?? new AiLeafAnalysisDto();
            }
            catch (JsonException)
            {
                var repaired = RepairTruncatedJson(cleaned);
                try
                {
                    parsed = JsonSerializer.Deserialize<AiLeafAnalysisDto>(repaired, options)
                        ?? new AiLeafAnalysisDto();
                }
                catch
                {
                    parsed = new AiLeafAnalysisDto
                    {
                        CommonName = "Detected Plant",
                        DetectedDisease = "Partial AI output — retry scan for full details",
                        ConfidenceScore = 0.5,
                        Recommendation = "Check leaf visually and re-run diagnosis if needed.",
                        TrajectoryForecast = "Monitor sensor trends closely."
                    };
                }
            }

            parsed.Thresholds = NormalizeThresholds(parsed.Thresholds);
            if (string.IsNullOrWhiteSpace(parsed.PlantFamily))
                parsed.PlantFamily = "Botanical Family (Unspecified)";
            if (string.IsNullOrWhiteSpace(parsed.CultivarOrVariety))
                parsed.CultivarOrVariety = "Standard / Wild Type";
            if (string.IsNullOrWhiteSpace(parsed.NativeHabitatAndCare))
                parsed.NativeHabitatAndCare = "Grows in well-drained soil with balanced light, temperature, and humidity suited to the species.";
            if (string.IsNullOrWhiteSpace(parsed.TrajectoryForecast))
                parsed.TrajectoryForecast = "If current conditions continue without adjustment, foliage vigor and stress levels will track along existing moisture, light, temperature, and humidity trends.";

            return parsed;
        }

        private static string StripMarkdownFences(string text)
        {
            var cleaned = text.Trim();
            if (cleaned.StartsWith("```"))
            {
                var firstNewline = cleaned.IndexOf('\n');
                if (firstNewline >= 0) cleaned = cleaned[(firstNewline + 1)..];
                var lastFence = cleaned.LastIndexOf("```");
                if (lastFence >= 0) cleaned = cleaned[..lastFence];
                cleaned = cleaned.Trim();
            }
            return cleaned;
        }

        private static string RepairTruncatedJson(string json)
        {
            var sb = new StringBuilder(json.Trim());
            bool inString = false;
            bool escaped = false;
            int openBraces = 0;
            int openBrackets = 0;

            foreach (char c in sb.ToString())
            {
                if (escaped)
                {
                    escaped = false;
                    continue;
                }
                if (c == '\\' && inString)
                {
                    escaped = true;
                    continue;
                }
                if (c == '"')
                {
                    inString = !inString;
                    continue;
                }
                if (!inString)
                {
                    if (c == '{') openBraces++;
                    else if (c == '}') openBraces = Math.Max(0, openBraces - 1);
                    else if (c == '[') openBrackets++;
                    else if (c == ']') openBrackets = Math.Max(0, openBrackets - 1);
                }
            }

            if (inString) sb.Append('"');
            for (int i = 0; i < openBrackets; i++) sb.Append(']');
            for (int i = 0; i < openBraces; i++) sb.Append('}');
            return sb.ToString();
        }

        private static string BuildAiPrompt(LiveTelemetrySnapshot live, string deviceCode)
        {
            var telemetrySection = live.Included
                ? $"""
                  Current Live Sensor Readings from {deviceCode} (Reading #{live.ReadingId ?? "latest"}):
                  - Soil Moisture: {(live.SoilMoisture.HasValue ? $"{live.SoilMoisture.Value:F1}%" : "N/A")}
                  - Light Intensity: {(live.LightIntensity.HasValue ? $"{live.LightIntensity.Value:F0} lux" : "N/A")}
                  - Air Temperature: {(live.AirTemperature.HasValue ? $"{live.AirTemperature.Value:F1} °C" : "N/A")}
                  - Air Humidity: {(live.AirHumidity.HasValue ? $"{live.AirHumidity.Value:F1}%" : "N/A")}

                  Compare these exact live numbers against the species' optimal ranges in your recommendation and trajectoryForecast.
                  """
                : $""" Live sensor readings were NOT attached for this scan (device {deviceCode}). Base your diagnosis and forecast on the leaf photo and general species care needs. """; return $$"""
                Analyze this plant leaf photo for a smart agriculture IoT system.
                {{telemetrySection}}

                Provide complete botanical and agronomic details, and return ONLY compact, valid JSON matching this exact schema:
                {
                  "commonName": "string",
                  "scientificName": "string",
                  "plantFamily": "string (e.g., Lamiaceae, Solanaceae, Caricaceae)",
                  "cultivarOrVariety": "string (specific variety or standard type)",
                  "nativeHabitatAndCare": "Where this plant is naturally found, where/how it grows (outdoor beds, containers, greenhouses, sun/shade), and its ideal environment in 2-3 clear sentences.",
                  "detectedDisease": "Current health status or specific disease/deficiency (e.g., NONE (HEALTHY) or Low Light Stress)",
                  "confidenceScore": 0.92,
                  "recommendation": "Actionable care and sensor adjustment advice in 1-2 sentences.",
                  "trajectoryForecast": "What will happen to the plant if its current status and environment/readings remain unchanged in 1-2 sentences.",
                  "thresholds": {
                    "soilMoisture": {
                      "optimal": { "min": 45, "max": 70 },
                      "warning": { "min": 35, "max": 82 },
                      "critical": { "min": 0, "max": 100 }
                    },
                    "lightIntensity": {
                      "optimal": { "min": 5000, "max": 25000 },
                      "warning": { "min": 1500, "max": 40000 },
                      "critical": { "min": 0, "max": 100000 }
                    },
                    "airTemperature": {
                      "optimal": { "min": 20, "max": 30 },
                      "warning": { "min": 15, "max": 36 },
                      "critical": { "min": -5, "max": 48 }
                    },
                    "airHumidity": {
                      "optimal": { "min": 50, "max": 70 },
                      "warning": { "min": 35, "max": 85 },
                      "critical": { "min": 0, "max": 100 }
                    }
                  }
                }
                Never leave plantFamily, cultivarOrVariety, nativeHabitatAndCare, or trajectoryForecast blank. Set species-specific optimal, warning, and critical min/max ranges for all 4 metrics.
                """;
        }

        public static ActivePlantState GetOrCreateActive(string deviceCode)
        {
            var code = string.IsNullOrWhiteSpace(deviceCode) ? "ESP32-FIELD-01" : deviceCode;
            return ActiveByDevice.GetOrAdd(code, _ => new ActivePlantState
            {
                DeviceCode = code,
                CommonName = "Awaiting AI Leaf Scan",
                Source = "SystemBaseline",
                Thresholds = DefaultThresholds()
            });
        }

        public static ActivePlantState SaveDetectedPlant(string deviceCode, AiLeafAnalysisDto parsed, string modelUsed = "gemini")
        {
            var code = string.IsNullOrWhiteSpace(deviceCode) ? "ESP32-FIELD-01" : deviceCode;
            var state = new ActivePlantState
            {
                DeviceCode = code,
                CommonName = string.IsNullOrWhiteSpace(parsed.CommonName) ? "Detected Plant" : parsed.CommonName.Trim(),
                ScientificName = parsed.ScientificName?.Trim() ?? "",
                PlantFamily = parsed.PlantFamily?.Trim() ?? "",
                CultivarOrVariety = parsed.CultivarOrVariety?.Trim() ?? "",
                NativeHabitatAndCare = parsed.NativeHabitatAndCare?.Trim() ?? "",
                Source = $"AI:{modelUsed}",
                Thresholds = NormalizeThresholds(parsed.Thresholds),
                UpdatedAtUtc = DateTime.UtcNow
            };
            ActiveByDevice[code] = state;
            return state;
        }

        public static string EvaluateStatus(double value, MetricThresholdSpec spec)
        {
            if (value >= spec.Optimal.Min && value <= spec.Optimal.Max)
                return "Optimal";
            if (value >= spec.Warning.Min && value <= spec.Warning.Max)
                return "Warning";
            return "Critical";
        }

        private static PlantThresholdsPayload NormalizeThresholds(PlantThresholdsPayload? t)
        {
            var def = DefaultThresholds();
            if (t == null) return def;
            return new PlantThresholdsPayload
            {
                SoilMoisture = ValidOrDefault(t.SoilMoisture, def.SoilMoisture),
                LightIntensity = ValidOrDefault(t.LightIntensity, def.LightIntensity),
                AirTemperature = ValidOrDefault(t.AirTemperature, def.AirTemperature),
                AirHumidity = ValidOrDefault(t.AirHumidity, def.AirHumidity)
            };
        }

        private static MetricThresholdSpec ValidOrDefault(MetricThresholdSpec? s, MetricThresholdSpec fallback)
        {
            if (s == null || s.Optimal.Max <= s.Optimal.Min) return fallback;
            return s;
        }

        private static PlantThresholdsPayload DefaultThresholds() => new()
        {
            SoilMoisture = new() { Optimal = new() { Min = 40, Max = 75 }, Warning = new() { Min = 30, Max = 85 }, Critical = new() { Min = 0, Max = 100 } },
            LightIntensity = new() { Optimal = new() { Min = 2000, Max = 35000 }, Warning = new() { Min = 500, Max = 50000 }, Critical = new() { Min = 0, Max = 100000 } },
            AirTemperature = new() { Optimal = new() { Min = 15, Max = 35 }, Warning = new() { Min = 10, Max = 40 }, Critical = new() { Min = -5, Max = 50 } },
            AirHumidity = new() { Optimal = new() { Min = 40, Max = 80 }, Warning = new() { Min = 25, Max = 90 }, Critical = new() { Min = 0, Max = 100 } }
        };
    }
}