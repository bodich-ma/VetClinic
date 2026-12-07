using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using myWebApi1.DTOs;
using myWebApi1.Models;
using myWebApi1.Services;

namespace myWebApi1.Controllers;

/// <summary>
/// Записи медичної карти (прийоми): CRUD + три бізнес-задачі варіанта 16.
/// Контролер лише приймає DTO, викликає сервіс і повертає HTTP-відповідь;
/// помилки бізнес-правил перетворює ExceptionHandlingMiddleware (400/404/409).
/// </summary>
[ApiController]
[Route("api/medical-card-entries")]
[Authorize]
[Produces("application/json")]
public class MedicalCardEntriesController : ControllerBase
{
    private readonly IMedicalCardEntryService _entries;
    private readonly IAppointmentBookingService _booking;
    private readonly IExaminationService _examination;
    private readonly IBillingService _billing;

    public MedicalCardEntriesController(IMedicalCardEntryService entries, IAppointmentBookingService booking,
        IExaminationService examination, IBillingService billing)
    {
        _entries = entries;
        _booking = booking;
        _examination = examination;
        _billing = billing;
    }

    // ---------------- CRUD ----------------
    [HttpGet]
    public async Task<ActionResult<List<MedicalCardEntryResponseDto>>> GetAll() => Ok(await _entries.GetAllAsync());

    [HttpGet("{id}")]
    public async Task<ActionResult<MedicalCardEntryResponseDto>> GetById(string id) => Ok(await _entries.GetByIdAsync(id));

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<MedicalCardEntryResponseDto>> Create(CreateMedicalCardEntryDto dto)
    {
        var created = await _entries.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<MedicalCardEntryResponseDto>> Update(string id, UpdateMedicalCardEntryDto dto) =>
        Ok(await _entries.UpdateAsync(id, dto));

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(string id)
    {
        await _entries.DeleteAsync(id);
        return NoContent();
    }

    // ---------------- Бізнес-задача 1 ----------------
    /// <summary>Реєстрація тварини та запис на первинний огляд.</summary>
    [HttpPost("register-appointment")]
    [ProducesResponseType(typeof(AppointmentResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentResponseDto>> RegisterAppointment(RegisterAppointmentRequestDto request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _booking.RegisterPetAndBookAppointmentAsync(request, userId);
        return CreatedAtAction(nameof(GetById), new { id = result.Entry.Id }, result);
    }

    // ---------------- Бізнес-задача 2 ----------------
    /// <summary>Проведення прийому та вакцинація (персонал клініки — Admin).</summary>
    [HttpPost("{id}/examination")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(ExaminationResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ExaminationResponseDto>> ConductExamination(string id, ExaminationRequestDto request) =>
        Ok(await _examination.ConductExaminationAsync(id, request));

    // ---------------- Бізнес-задача 3 ----------------
    /// <summary>Розрахунок вартості процедур, списання медикаментів, (опційно) підтвердження оплати.</summary>
    [HttpPost("{id}/invoice")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(InvoiceResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvoiceResponseDto>> GenerateInvoice(string id, GenerateInvoiceRequestDto request) =>
        Ok(await _billing.GenerateInvoiceAsync(id, request));

    /// <summary>Підтвердження оплати раніше сформованого рахунку → статус Paid + електронний витяг.</summary>
    [HttpPost("{id}/invoice/confirm-payment")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<InvoiceResponseDto>> ConfirmPayment(string id) =>
        Ok(await _billing.ConfirmPaymentAsync(id));

    /// <summary>Статистика оплачених рахунків за період [from; to), час UTC.</summary>
    [HttpGet("revenue-statistics")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<RevenueStatisticsDto>> GetRevenueStatistics([FromQuery] DateTime from, [FromQuery] DateTime to) =>
        Ok(await _billing.GetRevenueStatisticsAsync(from.ToUniversalTime(), to.ToUniversalTime()));
}
