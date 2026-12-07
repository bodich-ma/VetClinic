using AutoMapper;
using myWebApi1.DTOs;
using myWebApi1.Exceptions;
using myWebApi1.Models;
using myWebApi1.Repositories;

namespace myWebApi1.Services;

/// <summary>Бізнес-задача 1: реєстрація тварини та запис на первинний огляд.</summary>
public interface IAppointmentBookingService
{
    Task<AppointmentResponseDto> RegisterPetAndBookAppointmentAsync(RegisterAppointmentRequestDto request, string? currentUserId);
}

public class AppointmentBookingService : IAppointmentBookingService
{
    private readonly IPetRepository _pets;
    private readonly IVeterinarianRepository _vets;
    private readonly IMedicalCardEntryRepository _entries;
    private readonly IMapper _mapper;
    private readonly TimeProvider _clock;

    public AppointmentBookingService(IPetRepository pets, IVeterinarianRepository vets,
        IMedicalCardEntryRepository entries, IMapper mapper, TimeProvider clock)
    {
        _pets = pets;
        _vets = vets;
        _entries = entries;
        _mapper = mapper;
        _clock = clock;
    }

    public async Task<AppointmentResponseDto> RegisterPetAndBookAppointmentAsync(RegisterAppointmentRequestDto request, string? currentUserId)
    {
        // 1. Завантаження сутностей
        var vet = await _vets.GetByIdAsync(request.VeterinarianId)
                  ?? throw new NotFoundException("Ветеринара", request.VeterinarianId);

        // 2. Перевірки: електронний паспорт (повнота — валідатор DTO), унікальність мікрочипа
        if (!string.IsNullOrEmpty(request.Pet.MicrochipNumber) &&
            await _pets.GetByMicrochipAsync(request.Pet.MicrochipNumber) != null)
            throw new BusinessRuleException($"Тварина з мікрочипом {request.Pet.MicrochipNumber} вже зареєстрована.");

        var now = TrimToMinute(_clock.GetUtcNow().UtcDateTime);
        var isEmergency = request.Pet.Condition == PetCondition.Emergency;
        DateTime slotStart;
        string message;

        if (isEmergency)
        {
            // Позачергово: найближчий вільний час без попереднього запису.
            // Якщо обраний лікар не на зміні — беремо будь-якого чергового з найранішим вільним слотом.
            var candidates = vet.IsOnDuty ? new List<Veterinarian> { vet } : await _vets.GetOnDutyAsync();
            if (candidates.Count == 0)
                throw new BusinessRuleException("Немає жодного ветеринара на зміні (IsOnDuty == true) для екстреного прийому.");

            (vet, slotStart) = await PickEarliestAsync(candidates, now);
            message = $"Екстрений прийом (Emergency): призначено позачергово на {slotStart:yyyy-MM-dd HH:mm} UTC до {vet.FullName}.";
        }
        else
        {
            if (!vet.IsOnDuty)
                throw new BusinessRuleException($"Ветеринар {vet.FullName} не має активного графіку прийому (IsOnDuty == false).");

            slotStart = TrimToMinute(request.RequestedTime!.Value.ToUniversalTime());
            if (slotStart <= now)
                throw new BadRequestException("Час планового прийому має бути в майбутньому.");

            var overlapping = await _entries.GetActiveByVeterinarianAsync(vet.Id!, slotStart, slotStart.AddMinutes(MedicalCardEntry.SlotMinutes));
            if (overlapping.Count > 0)
            {
                var nearest = await FindNearestFreeSlotAsync(vet.Id!, slotStart);
                throw new BusinessRuleException(
                    $"Інтервал {slotStart:yyyy-MM-dd HH:mm}–{slotStart.AddMinutes(MedicalCardEntry.SlotMinutes):HH:mm} UTC у лікаря {vet.FullName} зайнятий. " +
                    $"Найближчий вільний слот: {nearest:yyyy-MM-dd HH:mm} UTC.");
            }
            message = $"Плановий прийом заброньовано: 30-хвилинний слот {slotStart:yyyy-MM-dd HH:mm} UTC.";
        }

        // 3–5. Створення пацієнта та запису у статусі Scheduled, збереження через репозиторії
        var pet = _mapper.Map<Pet>(request.Pet);
        pet.VaccinationStatus = VaccinationStatus.None;
        pet.OwnerUserId = currentUserId;
        await _pets.CreateAsync(pet);

        var entry = new MedicalCardEntry
        {
            PetId = pet.Id!,
            VeterinarianId = vet.Id!,
            AppointmentTime = slotStart,
            DurationMinutes = MedicalCardEntry.SlotMinutes,
            Status = AppointmentStatus.Scheduled,
            IsEmergency = isEmergency,
            Complaint = request.Complaint,
            CreatedAt = _clock.GetUtcNow().UtcDateTime
        };
        await _entries.CreateAsync(entry);

        return new AppointmentResponseDto
        {
            Pet = _mapper.Map<PetResponseDto>(pet),
            Veterinarian = _mapper.Map<VeterinarianResponseDto>(vet),
            Entry = _mapper.Map<MedicalCardEntryResponseDto>(entry),
            Message = message
        };
    }

    private async Task<(Veterinarian vet, DateTime slot)> PickEarliestAsync(IEnumerable<Veterinarian> vets, DateTime from)
    {
        (Veterinarian vet, DateTime slot)? best = null;
        foreach (var v in vets)
        {
            var slot = await FindNearestFreeSlotAsync(v.Id!, from);
            if (best == null || slot < best.Value.slot) best = (v, slot);
        }
        return best!.Value;
    }

    /// <summary>Перший 30-хвилинний інтервал від <paramref name="from"/>, що не перетинається з активними прийомами.</summary>
    private async Task<DateTime> FindNearestFreeSlotAsync(string vetId, DateTime from)
    {
        var busy = await _entries.GetActiveByVeterinarianAsync(vetId, from, from.AddDays(7));
        var candidate = from;
        foreach (var e in busy.OrderBy(e => e.AppointmentTime))
        {
            var end = e.AppointmentTime.AddMinutes(e.DurationMinutes);
            if (e.AppointmentTime < candidate.AddMinutes(MedicalCardEntry.SlotMinutes) && end > candidate)
                candidate = end;
        }
        return candidate;
    }

    private static DateTime TrimToMinute(DateTime t) =>
        new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, DateTimeKind.Utc);
}
