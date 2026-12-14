using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SabzETech.DTOs;
using SabzETech.Services;

namespace SabzETech.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AlertsController : ControllerBase
    {
        private readonly IAlertService _alertService;

        public AlertsController(IAlertService alertService)
        {
            _alertService = alertService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<AlertResponseDto>>> GetAlerts()
        {
            var alerts = await _alertService.GetAlertHistoryAsync(100);
            return Ok(alerts);
        }

        // GET: api/Alerts/active
        [HttpGet("active")]
        public async Task<ActionResult<IEnumerable<AlertResponseDto>>> GetActiveAlerts()
        {
            var alerts = await _alertService.GetActiveAlertsAsync();
            return Ok(alerts);
        }

        // GET: api/Alerts/history?count=50
        [HttpGet("history")]
        public async Task<ActionResult<IEnumerable<AlertResponseDto>>> GetAlertHistory([FromQuery] int count = 50)
        {
            var alerts = await _alertService.GetAlertHistoryAsync(count);
            return Ok(alerts);
        }

        // PUT: api/Alerts/5/resolve
        [HttpPut("{id}/resolve")]
        public async Task<IActionResult> ResolveAlert(long id, [FromBody] ResolveAlertDto dto)
        {
            var success = await _alertService.ResolveAlertAsync(id, dto);
            if (!success)
            {
                return NotFound(new { message = $"Alert with ID {id} was not found." });
            }

            return Ok(new { message = $"Alert #{id} has been marked as resolved.", alertId = id });
        }
    }
}