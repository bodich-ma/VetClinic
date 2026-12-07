using AutoMapper;
using myWebApi1.DTOs;
using myWebApi1.Exceptions;
using myWebApi1.Models;
using myWebApi1.Repositories;

namespace myWebApi1.Services;

/// <summary>Бізнес-задача 2: проведення прийому та вакцинація.</summary>
public interface IExaminationService
{
    Task<ExaminationResponseDto> ConductExaminationAsync(string entryId, ExaminationRequestDto request);
}

public class ExaminationService : IExaminationService
{
    private readonly IMedicalCardEntryRepository _entries;
    private readonly IPetRepository _pets;
    private readonly IMedicationRepository _medications;
    private readonly IMapper _mapper;
    private readonly TimeProvider _clock;

    public ExaminationService(IMedicalCardEntryRepository entries, IPetRepository pets,
        IMedicationRepository medications, IMapper mapper, TimeProvider clock)
    {
        _entries = entries;
        _pets = pets;
        _medications = medications;
        _mapper = mapper;
        _clock = clock;
    }

    public async Task<ExaminationResponseDto> ConductExaminationAsync(string entryId, ExaminationRequestDto request)
    {
        // 1. Завантаження сутностей
        var entry = await _entries.GetByIdAsync(entryId) ?? throw new NotFoundException("Запис медичної карти", entryId);

        // 2. Перевірка статусу: огляд лише для Scheduled або InProgress
        if (entry.Status is not (AppointmentStatus.Scheduled or AppointmentStatus.InProgress))
            throw new BusinessRuleException(
                $"Огляд оформлюється лише для записів у статусі Scheduled або InProgress. Поточний статус: {entry.Status}.");

        var pet = await _pets.GetByIdAsync(entry.PetId) ?? throw new NotFoundException("Тварину", entry.PetId);
        var now = _clock.GetUtcNow().UtcDateTime;

        // Вакцинація (необов'язково)
        if (!string.IsNullOrEmpty(request.VaccineId))
        {
            var vaccine = await _medications.GetByIdAsync(request.VaccineId)
                          ?? throw new NotFoundException("Вакцину", request.VaccineId);

            if (vaccine.Kind != MedicationKind.Vaccine)
                throw new BadRequestException($"Препарат «{vaccine.Name}» не є вакциною.");

            // Сумісність препарату з віком тварини
            if (pet.AgeMonths < vaccine.MinAgeMonths)
                throw new BusinessRuleException(
                    $"Вакцина «{vaccine.Name}» несумісна з віком тварини: мінімум {vaccine.MinAgeMonths} міс., тварині {pet.AgeMonths} міс.");

            if (vaccine.QuantityInStock < 1)
                throw new BusinessRuleException($"Вакцини «{vaccine.Name}» немає на складі.");

            // 3. Розрахунок дати ревакцинації (через 1 рік для щорічних вакцин)
            entry.Vaccination = new VaccinationRecord
            {
                VaccineId = vaccine.Id!,
                VaccineName = vaccine.Name,
                SerialNumber = request.VaccineSerialNumber!.Trim(),
                VaccinatedAt = now,
                RevaccinationDate = vaccine.IsAnnual ? now.AddYears(1) : null
            };

            // 4. Статус вакцинації тварини → UpToDate
            pet.VaccinationStatus = VaccinationStatus.UpToDate;
            await _pets.UpdateAsync(pet.Id!, pet);
        }

        // 4. Фіксація результатів огляду, запис → Completed
        entry.Diagnosis = request.Diagnosis.Trim();
        entry.Recommendations = request.Recommendations;
        if (entry.Vaccination?.RevaccinationDate is { } revac)
            entry.Recommendations = $"{entry.Recommendations} Ревакцинація: {revac:yyyy-MM-dd}.".Trim();
        entry.Status = AppointmentStatus.Completed;

        // 5. Збереження
        await _entries.UpdateAsync(entry.Id!, entry);

        return new ExaminationResponseDto
        {
            Entry = _mapper.Map<MedicalCardEntryResponseDto>(entry),
            Pet = _mapper.Map<PetResponseDto>(pet)
        };
    }
}
