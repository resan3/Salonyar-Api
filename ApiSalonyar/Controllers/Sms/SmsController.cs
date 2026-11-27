using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ApiSalonyar.Models;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers.Sms
{
    [Route("api/[controller]")]
    [ApiController]
    public class SmsController : ControllerBase
    {
        private readonly ISmsService _sms;

        public SmsController(ISmsService sms) => _sms = sms;

        // ── Settings ─────────────────────────────────────────────
        [HttpGet("settings/{branchId}")]
        public async Task<ActionResult<SmsSettingsDto>> GetSettings(int branchId)
        {
            var result = await _sms.GetSettingsAsync(branchId);
            return Ok(result);
        }

        [HttpPut("settings")]
        public async Task<ActionResult<SmsSettingsDto>> SaveSettings(
            [FromBody] SaveSmsSettingsRequest req)
        {
            var userId = GetUserId();
            var result = await _sms.SaveSettingsAsync(req, userId);
            return Ok(result);
        }

        [HttpPost("settings/test/{branchId}")]
        public async Task<IActionResult> TestConnection(int branchId)
        {
            var ok = await _sms.TestConnectionAsync(branchId);
            return Ok(new { success = ok });
        }

        // ── Templates ─────────────────────────────────────────────
        [HttpGet("templates")]
        public async Task<ActionResult<IEnumerable<SmsTemplateDto>>> GetTemplates(
            [FromQuery] int branchId)
        {
            var result = await _sms.GetTemplatesAsync(branchId);
            return Ok(result);
        }

        [HttpPut("templates")]
        public async Task<ActionResult<SmsTemplateDto>> SaveTemplate(
            [FromBody] SaveSmsTemplateRequest req)
        {
            var result = await _sms.SaveTemplateAsync(req);
            return Ok(result);
        }

        [HttpDelete("templates/{id}")]
        public async Task<IActionResult> DeleteTemplate(int id)
        {
            await _sms.DeleteTemplateAsync(id);
            return NoContent();
        }

        // ── Send ──────────────────────────────────────────────────
        [HttpPost("send/reservation")]
        public async Task<IActionResult> SendAfterReservation(
            [FromBody] SendAfterReservationRequest req)
        {
            var userId = GetUserId();
            var result = await _sms.SendAfterReservationAsync(req, userId);
            return Ok(new { result });
        }

        [HttpPost("send/bulk")]
        public async Task<IActionResult> BulkSend([FromBody] BulkSendRequest req)
        {
            var userId = GetUserId();
            var result = await _sms.BulkSendAsync(req, userId);
            return Ok(new { result });
        }

        [HttpPost("preview")]
        public async Task<ActionResult<PreviewTemplateResult>> PreviewTemplate(
            [FromBody] PreviewTemplateRequest req)
        {
            var result = await _sms.PreviewTemplateAsync(req.ReservationId, req.TemplateId);
            return Ok(result);
        }

        // ── Queue ─────────────────────────────────────────────────
        [HttpGet("queue")]
        public async Task<ActionResult<IEnumerable<SmsQueueDto>>> GetQueue(
            [FromQuery] int branchId)
        {
            var result = await _sms.GetQueueAsync(branchId);
            return Ok(result);
        }

        [HttpDelete("queue/{id}")]
        public async Task<IActionResult> CancelQueue(int id)
        {
            await _sms.CancelQueueItemAsync(id);
            return NoContent();
        }

        // ── Logs ──────────────────────────────────────────────────
        [HttpGet("logs")]
        public async Task<ActionResult<SmsLogPagedResult>> GetLogs(
            [FromQuery] SmsLogFilter filter)
        {
            var result = await _sms.GetLogsAsync(filter);
            return Ok(result);
        }

        // ── Helper ───────────────────────────────────────────────
        private int GetUserId()
        {
            var claim = User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)
                        ?? User?.FindFirst("sub")
                        ?? User?.FindFirst("UserId")
                        ?? User?.FindFirst("userId")
                        ?? User?.FindFirst("id");
            return int.TryParse(claim?.Value, out var id) && id > 0 ? id : 0;
        }
    }
}
