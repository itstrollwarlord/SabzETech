using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SabzETech.Data;
using SabzETech.DTOs;
using SabzETech.Models;

namespace SabzETech.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CropsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public CropsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/Crops
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Crop>>> GetCrops()
        {
            return Ok(await _context.Crops.ToListAsync());
        }

        // POST: api/Crops
        [HttpPost]
        public async Task<IActionResult> CreateCrop([FromBody] CreateCropDTO dto)
        {
            var crop = new Crop
            {
                Name = dto.Name,
                Variety = dto.Variety,
                MinSoilMoisture = dto.MinSoilMoisture,
                MaxSoilMoisture = dto.MaxSoilMoisture,
                MinPh = dto.MinPh,
                MaxPh = dto.MaxPh,
                MinLight = dto.MinLight,
                MaxLight = dto.MaxLight,
                MinHumidity = dto.MinHumidity,
                MaxHumidity = dto.MaxHumidity,
                MinTemperature = dto.MinTemperature,
                MaxTemperature = dto.MaxTemperature
            };

            _context.Crops.Add(crop);
            await _context.SaveChangesAsync();

            return Ok(new { message = $"Crop '{crop.Name}' created successfully.", cropId = crop.Id });
        }
    }
}