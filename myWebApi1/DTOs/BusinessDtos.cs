namespace myWebApi1.DTOs;

// ---------- Задача 1: реєстрація тварини та запис на первинний огляд ----------
public class RegisterAppointmentRequestDto
{
    /// <summary>Електронний паспорт нової тварини.</summary>
    public CreatePetDto Pet { get; set; } = new();
    public string VeterinarianId { get; set; } = string.Empty;

    /// <summary>Бажаний час (UTC). Для Emergency ігнорується — час підбирається автоматично.</summary>
    public DateTime? RequestedTime { get; set; }
    public string? Complaint { get; set; }
}

public class AppointmentResponseDto
{
    public PetResponseDto Pet { get; set; } = new();
    public VeterinarianResponseDto Veterinarian { get; set; } = new();
    public MedicalCardEntryResponseDto Entry { get; set; } = new();
    public string Message { get; set; } = string.Empty;
}

// ---------- Задача 2: проведення прийому та вакцинація ----------
public class ExaminationRequestDto
{
    public string Diagnosis { get; set; } = string.Empty;
    public string? Recommendations { get; set; }

    /// <summary>Id вакцини зі складу; null — без вакцинації.</summary>
    public string? VaccineId { get; set; }
    public string? VaccineSerialNumber { get; set; }
}

public class ExaminationResponseDto
{
    public MedicalCardEntryResponseDto Entry { get; set; } = new();
    public PetResponseDto Pet { get; set; } = new();
}

// ---------- Задача 3: розрахунок вартості та списання медикаментів ----------
public class ProcedureItemDto
{
    public string Name { get; set; } = string.Empty;
    public decimal Cost { get; set; }
}

public class MedicationUsageDto
{
    public string MedicationId { get; set; } = string.Empty;
    public int Quantity { get; set; }
}

public class GenerateInvoiceRequestDto
{
    public List<ProcedureItemDto> Procedures { get; set; } = new();
    public List<MedicationUsageDto> Medications { get; set; } = new();

    /// <summary>true — оплату підтверджено одразу; рахунок отримує статус Paid.</summary>
    public bool PaymentConfirmed { get; set; }
}

/// <summary>Електронний витяг для власника з рекомендаціями лікаря.</summary>
public class ElectronicStatementDto
{
    public string Clinic { get; set; } = "Healthy Pet";
    public string PetName { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string Veterinarian { get; set; } = string.Empty;
    public DateTime AppointmentTime { get; set; }
    public string? Diagnosis { get; set; }
    public string? Recommendations { get; set; }
    public VaccinationResponseDto? Vaccination { get; set; }
    public decimal TotalPaid { get; set; }
    public DateTime PaidAt { get; set; }
}

/// <summary>Статистика оплачених рахунків за період [From; To).</summary>
public class RevenueStatisticsDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public int PaidInvoices { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal AverageInvoice { get; set; }
    public decimal MaxInvoice { get; set; }
    public decimal TotalDiscount { get; set; }

    /// <summary>Лікар із найбільшою виручкою; null, якщо оплачених рахунків немає.</summary>
    public string? TopVeterinarian { get; set; }
}

public class InvoiceResponseDto
{
    public string EntryId { get; set; } = string.Empty;
    public BillResponseDto Bill { get; set; } = new();

    /// <summary>Заповнюється лише після підтвердження оплати.</summary>
    public ElectronicStatementDto? Statement { get; set; }
}
