using AutoMapper;
using myWebApi1.DTOs;
using myWebApi1.Exceptions;
using myWebApi1.Models;
using myWebApi1.Repositories;

namespace myWebApi1.Services;

/// <summary>Бізнес-задача 3: розрахунок вартості процедур та списання медикаментів.</summary>
public interface IBillingService
{
    Task<InvoiceResponseDto> GenerateInvoiceAsync(string entryId, GenerateInvoiceRequestDto request);
    Task<InvoiceResponseDto> ConfirmPaymentAsync(string entryId);

    /// <summary>Статистика оплачених рахунків за період [from; to).</summary>
    Task<RevenueStatisticsDto> GetRevenueStatisticsAsync(DateTime from, DateTime to);
}

public class BillingService : IBillingService
{
    public const decimal SocialDiscountRate = 0.20m;

    private readonly IMedicalCardEntryRepository _entries;
    private readonly IPetRepository _pets;
    private readonly IVeterinarianRepository _vets;
    private readonly IMedicationRepository _medications;
    private readonly IMapper _mapper;
    private readonly TimeProvider _clock;

    public BillingService(IMedicalCardEntryRepository entries, IPetRepository pets, IVeterinarianRepository vets,
        IMedicationRepository medications, IMapper mapper, TimeProvider clock)
    {
        _entries = entries;
        _pets = pets;
        _vets = vets;
        _medications = medications;
        _mapper = mapper;
        _clock = clock;
    }

    public async Task<InvoiceResponseDto> GenerateInvoiceAsync(string entryId, GenerateInvoiceRequestDto request)
    {
        // 1. Завантаження сутностей
        var entry = await _entries.GetByIdAsync(entryId) ?? throw new NotFoundException("Запис медичної карти", entryId);

        // 2. Перевірки стану
        if (entry.Bill != null || entry.Status == AppointmentStatus.Paid)
            throw new BusinessRuleException("Рахунок для цього прийому вже сформовано.");
        if (entry.Status != AppointmentStatus.Completed)
            throw new BusinessRuleException($"Рахунок формується лише після завершення огляду (Completed). Поточний статус: {entry.Status}.");

        var pet = await _pets.GetByIdAsync(entry.PetId) ?? throw new NotFoundException("Тварину", entry.PetId);
        var vet = await _vets.GetByIdAsync(entry.VeterinarianId) ?? throw new NotFoundException("Ветеринара", entry.VeterinarianId);

        // Використані медикаменти: з запиту + введена під час огляду вакцина (1 доза)
        var usage = request.Medications
            .GroupBy(m => m.MedicationId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Quantity));
        if (entry.Vaccination != null)
            usage[entry.Vaccination.VaccineId] = usage.GetValueOrDefault(entry.Vaccination.VaccineId) + 1;

        var stock = (await _medications.GetByIdsAsync(usage.Keys)).ToDictionary(m => m.Id!);
        var missing = usage.Keys.FirstOrDefault(id => !stock.ContainsKey(id));
        if (missing != null) throw new NotFoundException("Медикамент", missing);

        var shortages = usage.Where(u => stock[u.Key].QuantityInStock < u.Value)
            .Select(u => $"«{stock[u.Key].Name}» (потрібно {u.Value}, на складі {stock[u.Key].QuantityInStock})")
            .ToList();
        if (shortages.Count > 0)
            throw new BusinessRuleException("Недостатньо медикаментів на складі: " + string.Join(", ", shortages));

        // 3. Розрахунок: ЦінаКонсультації + Σ(ВартістьПроцедур) + Σ(ВартістьЛіків); знижка 20% лише на огляд
        var consultation = vet.ConsultationPrice;
        var discount = pet.IsSocialOrRescued ? Math.Round(consultation * SocialDiscountRate, 2) : 0m;

        var procedureLines = _mapper.Map<List<BillLine>>(request.Procedures);
        var medicationLines = usage.Select(u => new BillLine
        {
            Name = stock[u.Key].Name,
            Quantity = u.Value,
            UnitPrice = stock[u.Key].UnitPrice,
            Amount = stock[u.Key].UnitPrice * u.Value
        }).ToList();

        var bill = new Bill
        {
            ConsultationPrice = consultation,
            ConsultationDiscount = discount,
            Procedures = procedureLines,
            Medications = medicationLines,
            ProceduresCost = procedureLines.Sum(l => l.Amount),
            MedicationsCost = medicationLines.Sum(l => l.Amount),
            IssuedAt = _clock.GetUtcNow().UtcDateTime,
            Status = BillStatus.Issued
        };
        bill.Total = consultation - discount + bill.ProceduresCost + bill.MedicationsCost;

        // 4. Автоматичне списання зі складу (атомарно для кожної позиції, з компенсацією)
        var writtenOff = new List<(string id, int qty)>();
        foreach (var (id, qty) in usage)
        {
            if (!await _medications.TryWriteOffAsync(id, qty))
            {
                foreach (var done in writtenOff) await _medications.RestockAsync(done.id, done.qty);
                throw new BusinessRuleException($"Не вдалося списати «{stock[id].Name}»: залишок змінився під час операції.");
            }
            writtenOff.Add((id, qty));
        }

        entry.Bill = bill;
        if (request.PaymentConfirmed) MarkPaid(entry);

        // 5. Збереження
        await _entries.UpdateAsync(entry.Id!, entry);
        return BuildResponse(entry, pet, vet);
    }

    public async Task<InvoiceResponseDto> ConfirmPaymentAsync(string entryId)
    {
        var entry = await _entries.GetByIdAsync(entryId) ?? throw new NotFoundException("Запис медичної карти", entryId);
        if (entry.Bill == null)
            throw new BusinessRuleException("Рахунок ще не сформовано — спочатку виконайте розрахунок вартості.");
        if (entry.Bill.Status == BillStatus.Paid)
            throw new BusinessRuleException("Рахунок уже оплачено.");

        var pet = await _pets.GetByIdAsync(entry.PetId) ?? throw new NotFoundException("Тварину", entry.PetId);
        var vet = await _vets.GetByIdAsync(entry.VeterinarianId) ?? throw new NotFoundException("Ветеринара", entry.VeterinarianId);

        MarkPaid(entry);
        await _entries.UpdateAsync(entry.Id!, entry);
        return BuildResponse(entry, pet, vet);
    }

    public async Task<RevenueStatisticsDto> GetRevenueStatisticsAsync(DateTime from, DateTime to)
    {
        if (from >= to)
            throw new BadRequestException("Початок періоду має бути раніше його кінця.");

        var paid = await _entries.GetPaidAsync(from, to);
        var result = new RevenueStatisticsDto { From = from, To = to, PaidInvoices = paid.Count };
        if (paid.Count == 0) return result;

        var bills = paid.Select(e => e.Bill!).ToList();
        result.TotalRevenue = bills.Sum(b => b.Total);
        result.AverageInvoice = Math.Round(bills.Average(b => b.Total), 2);
        result.MaxInvoice = bills.Max(b => b.Total);
        result.TotalDiscount = bills.Sum(b => b.ConsultationDiscount);

        var topVetId = paid
            .GroupBy(e => e.VeterinarianId)
            .OrderByDescending(g => g.Sum(e => e.Bill!.Total))
            .First().Key;
        result.TopVeterinarian = (await _vets.GetByIdAsync(topVetId))?.FullName;
        return result;
    }

    private void MarkPaid(MedicalCardEntry entry)
    {
        entry.Bill!.Status = BillStatus.Paid;
        entry.Bill.PaidAt = _clock.GetUtcNow().UtcDateTime;
        entry.Status = AppointmentStatus.Paid;
    }

    private InvoiceResponseDto BuildResponse(MedicalCardEntry entry, Pet pet, Veterinarian vet) => new()
    {
        EntryId = entry.Id!,
        Bill = _mapper.Map<BillResponseDto>(entry.Bill),
        Statement = entry.Bill!.Status != BillStatus.Paid ? null : new ElectronicStatementDto
        {
            PetName = $"{pet.Name} ({pet.Species}, {pet.Breed})",
            OwnerName = pet.OwnerName,
            Veterinarian = $"{vet.FullName}, {vet.Specialization}",
            AppointmentTime = entry.AppointmentTime,
            Diagnosis = entry.Diagnosis,
            Recommendations = entry.Recommendations,
            Vaccination = _mapper.Map<VaccinationResponseDto?>(entry.Vaccination),
            TotalPaid = entry.Bill.Total,
            PaidAt = entry.Bill.PaidAt!.Value
        }
    };
}
