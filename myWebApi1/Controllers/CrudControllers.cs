using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using myWebApi1.DTOs;
using myWebApi1.Models;
using myWebApi1.Services;

namespace myWebApi1.Controllers;

/// <summary>
/// Пацієнти. Читати та реєструвати може будь-який автентифікований користувач,
/// редагувати й видаляти — лише Admin.
/// </summary>
[ApiController]
[Route("api/pets")]
[Authorize]
[Produces("application/json")]
public class PetsController : ControllerBase
{
    private readonly IPetService _service;
    private readonly IMedicalCardEntryService _entries;

    public PetsController(IPetService service, IMedicalCardEntryService entries)
    {
        _service = service;
        _entries = entries;
    }

    [HttpGet]
    public async Task<ActionResult<List<PetResponseDto>>> GetAll() => Ok(await _service.GetAllAsync());

    [HttpGet("{id}")]
    public async Task<ActionResult<PetResponseDto>> GetById(string id) => Ok(await _service.GetByIdAsync(id));

    /// <summary>Медична історія тварини.</summary>
    [HttpGet("{id}/medical-card")]
    public async Task<ActionResult<List<MedicalCardEntryResponseDto>>> GetMedicalCard(string id) =>
        Ok(await _entries.GetByPetAsync(id));

    [HttpPost]
    public async Task<ActionResult<PetResponseDto>> Create(CreatePetDto dto)
    {
        var created = await _service.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<PetResponseDto>> Update(string id, UpdatePetDto dto) =>
        Ok(await _service.UpdateAsync(id, dto));

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(string id)
    {
        await _service.DeleteAsync(id);
        return NoContent();
    }
}

/// <summary>Ветеринари. Перегляд — будь-який користувач, зміни — лише Admin.</summary>
[ApiController]
[Route("api/veterinarians")]
[Authorize]
[Produces("application/json")]
public class VeterinariansController : ControllerBase
{
    private readonly IVeterinarianService _service;
    public VeterinariansController(IVeterinarianService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<List<VeterinarianResponseDto>>> GetAll() => Ok(await _service.GetAllAsync());

    [HttpGet("{id}")]
    public async Task<ActionResult<VeterinarianResponseDto>> GetById(string id) => Ok(await _service.GetByIdAsync(id));

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<VeterinarianResponseDto>> Create(CreateVeterinarianDto dto)
    {
        var created = await _service.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<VeterinarianResponseDto>> Update(string id, UpdateVeterinarianDto dto) =>
        Ok(await _service.UpdateAsync(id, dto));

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(string id)
    {
        await _service.DeleteAsync(id);
        return NoContent();
    }
}

/// <summary>Склад клініки (ліки, вакцини, матеріали). Лише Admin може змінювати залишки.</summary>
[ApiController]
[Route("api/medications")]
[Authorize]
[Produces("application/json")]
public class MedicationsController : ControllerBase
{
    private readonly IMedicationService _service;
    public MedicationsController(IMedicationService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<List<MedicationResponseDto>>> GetAll() => Ok(await _service.GetAllAsync());

    [HttpGet("{id}")]
    public async Task<ActionResult<MedicationResponseDto>> GetById(string id) => Ok(await _service.GetByIdAsync(id));

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<MedicationResponseDto>> Create(CreateMedicationDto dto)
    {
        var created = await _service.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<MedicationResponseDto>> Update(string id, UpdateMedicationDto dto) =>
        Ok(await _service.UpdateAsync(id, dto));

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(string id)
    {
        await _service.DeleteAsync(id);
        return NoContent();
    }
}
