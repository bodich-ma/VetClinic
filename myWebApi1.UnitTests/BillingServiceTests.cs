using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using myWebApi1.DTOs;
using myWebApi1.Exceptions;
using myWebApi1.Mapping;
using myWebApi1.Models;
using myWebApi1.Repositories;
using myWebApi1.Services;

namespace myWebApi1.UnitTests;

public class BillingServiceTests
{
    private const string EntryId = "entry-1", PetId = "pet-1", VetId = "vet-1", VaccineId = "vaccine-1", MedicineId = "medicine-1";
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly Mock<IMedicalCardEntryRepository> _entries = new();
    private readonly Mock<IPetRepository> _pets = new();
    private readonly Mock<IVeterinarianRepository> _vets = new();
    private readonly Mock<IMedicationRepository> _medications = new();
    private readonly BillingService _service;

    private readonly MedicalCardEntry _entry = new()
    {
        Id = EntryId, PetId = PetId, VeterinarianId = VetId, Status = AppointmentStatus.Completed
    };
    private readonly Pet _pet = new() { Id = PetId, Name = "Р‘Р°СЂСЃРёРє", OwnerName = "РћР»РµРЅР°", Species = "РљС–С‚", Breed = "РЎС–Р°РјСЃСЊРєР°" };

    public BillingServiceTests()
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(Now);
        var mapper = new MapperConfiguration(c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();

        _entries.Setup(r => r.GetByIdAsync(EntryId)).ReturnsAsync(_entry);
        _entries.Setup(r => r.UpdateAsync(EntryId, It.IsAny<MedicalCardEntry>())).ReturnsAsync(true);
        _pets.Setup(r => r.GetByIdAsync(PetId)).ReturnsAsync(_pet);
        _vets.Setup(r => r.GetByIdAsync(VetId)).ReturnsAsync(
            new Veterinarian { Id = VetId, FullName = "Р†РІР°РЅ РџРµС‚СЂРµРЅРєРѕ", Specialization = "РҐС–СЂСѓСЂРі", ConsultationPrice = 500m });
        SetupStock(vaccine: 5, medicine: 10);
        _medications.Setup(r => r.TryWriteOffAsync(It.IsAny<string>(), It.IsAny<int>())).ReturnsAsync(true);

        _service = new BillingService(_entries.Object, _pets.Object, _vets.Object, _medications.Object, mapper, clock.Object);
    }

    // ---------- GenerateInvoiceAsync ----------
    [Theory]
    [InlineData(false, 0, 999)]   // 500 + 250 + 2 * 45
    [InlineData(true, 100, 740)]  // Р·РЅРёР¶РєР° 20% Р»РёС€Рµ РЅР° РєРѕРЅСЃСѓР»СЊС‚Р°С†С–СЋ
    public async Task GenerateInvoiceAsync_CompletedEntry_CalculatesTotalAndDiscount(bool isSocial, decimal discount, decimal total)
    {
        // Arrange
        _pet.IsSocialOrRescued = isSocial;

        // Act
        var result = await _service.GenerateInvoiceAsync(EntryId, CreateRequest());

        // Assert
        Assert.Equal(discount, result.Bill.ConsultationDiscount);
        Assert.Equal(total, result.Bill.Total);
        Assert.Equal(BillStatus.Issued, result.Bill.Status);
        Assert.Null(result.Statement);
        _medications.Verify(r => r.TryWriteOffAsync(MedicineId, 2), Times.Once);
        _entries.Verify(r => r.UpdateAsync(EntryId, _entry), Times.Once);
    }

    [Fact]
    public async Task GenerateInvoiceAsync_EntryWithVaccination_AddsAndWritesOffOneDose()
    {
        // Arrange
        _entry.Vaccination = new VaccinationRecord { VaccineId = VaccineId, VaccineName = "Rabisin" };

        // Act
        var result = await _service.GenerateInvoiceAsync(EntryId, new GenerateInvoiceRequestDto());

        // Assert
        Assert.Equal(780m, result.Bill.Total); // 500 + 280
        _medications.Verify(r => r.TryWriteOffAsync(VaccineId, 1), Times.Once);
    }

    [Fact]
    public async Task GenerateInvoiceAsync_PaymentConfirmed_MarksPaidAndReturnsStatement()
    {
        // Arrange
        _entry.Recommendations = "РЎРїРѕРєС–Р№ 3 РґРЅС–";
        var request = CreateRequest();
        request.PaymentConfirmed = true;

        // Act
        var result = await _service.GenerateInvoiceAsync(EntryId, request);

        // Assert
        Assert.Equal(AppointmentStatus.Paid, _entry.Status);
        Assert.NotNull(result.Statement);
        Assert.Equal(Now.UtcDateTime, result.Statement.PaidAt);
        Assert.Equal("РЎРїРѕРєС–Р№ 3 РґРЅС–", result.Statement.Recommendations);
    }

    [Fact]
    public async Task GenerateInvoiceAsync_EmptyRequest_ChargesOnlyConsultation()
    {
        // Act
        var result = await _service.GenerateInvoiceAsync(EntryId, new GenerateInvoiceRequestDto());

        // Assert
        Assert.Equal(500m, result.Bill.Total);
        Assert.Empty(result.Bill.Medications);
        _medications.Verify(r => r.TryWriteOffAsync(It.IsAny<string>(), It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task GenerateInvoiceAsync_MissingEntry_ThrowsNotFound()
    {
        // Act
        Task Act() => _service.GenerateInvoiceAsync("missing", CreateRequest());

        // Assert
        await Assert.ThrowsAsync<NotFoundException>(Act);
        _entries.Verify(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<MedicalCardEntry>()), Times.Never);
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled)]
    [InlineData(AppointmentStatus.InProgress)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Paid)]
    public async Task GenerateInvoiceAsync_WrongStatus_ThrowsBusinessRule(AppointmentStatus status)
    {
        // Arrange
        _entry.Status = status;

        // Act
        Task Act() => _service.GenerateInvoiceAsync(EntryId, CreateRequest());

        // Assert
        await Assert.ThrowsAsync<BusinessRuleException>(Act);
        VerifyNothingSaved();
    }

    [Fact]
    public async Task GenerateInvoiceAsync_NotEnoughStock_ThrowsAndSavesNothing()
    {
        // Arrange
        SetupStock(vaccine: 5, medicine: 1);

        // Act
        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.GenerateInvoiceAsync(EntryId, CreateRequest()));

        // Assert
        Assert.Contains("РїРѕС‚СЂС–Р±РЅРѕ 2, РЅР° СЃРєР»Р°РґС– 1", exception.Message);
        VerifyNothingSaved();
    }

    [Fact]
    public async Task GenerateInvoiceAsync_SecondWriteOffFails_RestocksFirstItem()
    {
        // Arrange: РјС–Р¶ РїРµСЂРµРІС–СЂРєРѕСЋ Р·Р°Р»РёС€РєСѓ С‚Р° СЃРїРёСЃР°РЅРЅСЏРј РІР°РєС†РёРЅСѓ Р·Р°Р±СЂР°РІ С–РЅС€РёР№ Р·Р°РїРёС‚
        _entry.Vaccination = new VaccinationRecord { VaccineId = VaccineId };
        _medications.Setup(r => r.TryWriteOffAsync(VaccineId, 1)).ReturnsAsync(false);

        // Act
        Task Act() => _service.GenerateInvoiceAsync(EntryId, CreateRequest());

        // Assert
        await Assert.ThrowsAsync<BusinessRuleException>(Act);
        _medications.Verify(r => r.RestockAsync(MedicineId, 2), Times.Once);
        _entries.Verify(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<MedicalCardEntry>()), Times.Never);
    }

    // ---------- ConfirmPaymentAsync ----------
    [Fact]
    public async Task ConfirmPaymentAsync_NoBill_ThrowsBusinessRule()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _service.ConfirmPaymentAsync(EntryId));
    }

    [Fact]
    public async Task ConfirmPaymentAsync_AlreadyPaid_ThrowsBusinessRule()
    {
        // Arrange
        _entry.Bill = new Bill { Status = BillStatus.Paid };

        // Act + Assert
        await Assert.ThrowsAsync<BusinessRuleException>(() => _service.ConfirmPaymentAsync(EntryId));
    }

    // ---------- GetRevenueStatisticsAsync ----------
    [Fact]
    public async Task GetRevenueStatisticsAsync_SeveralPaidEntries_ReturnsAggregates()
    {
        // Arrange
        var (from, to) = (new DateTime(2026, 12, 1), new DateTime(2027, 1, 1));
        _entries.Setup(r => r.GetPaidAsync(from, to)).ReturnsAsync(
        [
            PaidEntry("vet-2", 800m, 0m),
            PaidEntry(VetId, 500m, 100m),
            PaidEntry(VetId, 700m, 50m)
        ]);

        // Act
        var result = await _service.GetRevenueStatisticsAsync(from, to);

        // Assert: Сѓ vet-1 СЃСѓРјР° 1200, Сѓ vet-2 вЂ“ 800
        Assert.Equal(3, result.PaidInvoices);
        Assert.Equal(2000m, result.TotalRevenue);
        Assert.Equal(666.67m, result.AverageInvoice);
        Assert.Equal(800m, result.MaxInvoice);
        Assert.Equal(150m, result.TotalDiscount);
        Assert.Equal("Р†РІР°РЅ РџРµС‚СЂРµРЅРєРѕ", result.TopVeterinarian);
        _entries.Verify(r => r.GetPaidAsync(from, to), Times.Once);
    }

    [Fact]
    public async Task GetRevenueStatisticsAsync_NoPaidEntries_ReturnsZeros()
    {
        // Arrange
        _entries.Setup(r => r.GetPaidAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>())).ReturnsAsync([]);

        // Act
        var result = await _service.GetRevenueStatisticsAsync(new DateTime(2026, 1, 1), new DateTime(2026, 2, 1));

        // Assert
        Assert.Equal(0, result.PaidInvoices);
        Assert.Equal(0m, result.AverageInvoice);
        Assert.Null(result.TopVeterinarian);
        _vets.Verify(r => r.GetByIdAsync(It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetRevenueStatisticsAsync_InvalidPeriod_ThrowsBadRequest(int days)
    {
        // Arrange
        var from = new DateTime(2026, 12, 1);

        // Act
        Task Act() => _service.GetRevenueStatisticsAsync(from, from.AddDays(days));

        // Assert
        await Assert.ThrowsAsync<BadRequestException>(Act);
        _entries.Verify(r => r.GetPaidAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Never);
    }

    // ---------- Р”РѕРїРѕРјС–Р¶РЅС– РјРµС‚РѕРґРё ----------
    private static GenerateInvoiceRequestDto CreateRequest() => new()
    {
        Procedures = [new ProcedureItemDto { Name = "РЈР—Р”", Cost = 250m }],
        Medications = [new MedicationUsageDto { MedicationId = MedicineId, Quantity = 2 }]
    };

    private static MedicalCardEntry PaidEntry(string vetId, decimal total, decimal discount) => new()
    {
        VeterinarianId = vetId,
        Status = AppointmentStatus.Paid,
        Bill = new Bill { Total = total, ConsultationDiscount = discount, Status = BillStatus.Paid }
    };

    private void SetupStock(int vaccine, int medicine)
    {
        Medication[] stock =
        [
            new() { Id = VaccineId, Name = "Rabisin", Kind = MedicationKind.Vaccine, UnitPrice = 280m, QuantityInStock = vaccine },
            new() { Id = MedicineId, Name = "РђРјРѕРєСЃРёС†РёР»С–РЅ", UnitPrice = 45m, QuantityInStock = medicine }
        ];
        _medications.Setup(r => r.GetByIdsAsync(It.IsAny<IEnumerable<string>>()))
            .ReturnsAsync((IEnumerable<string> ids) => stock.Where(m => ids.Contains(m.Id)).ToList());
    }

    private void VerifyNothingSaved()
    {
        _medications.Verify(r => r.TryWriteOffAsync(It.IsAny<string>(), It.IsAny<int>()), Times.Never);
        _entries.Verify(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<MedicalCardEntry>()), Times.Never);
    }
}
