using myWebApi1.Models;

namespace myWebApi1.DTOs;

// ---------- Pet ----------
public class CreatePetDto
{
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string Breed { get; set; } = string.Empty;
    public int AgeMonths { get; set; }
    public string? MicrochipNumber { get; set; }
    public PetCondition Condition { get; set; } = PetCondition.Normal;
    public bool IsSocialOrRescued { get; set; }
}

public class UpdatePetDto : CreatePetDto
{
    public VaccinationStatus VaccinationStatus { get; set; }
}

public class PetResponseDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string Breed { get; set; } = string.Empty;
    public int AgeMonths { get; set; }
    public string? MicrochipNumber { get; set; }
    public PetCondition Condition { get; set; }
    public VaccinationStatus VaccinationStatus { get; set; }
    public bool IsSocialOrRescued { get; set; }
}

// ---------- Veterinarian ----------
public class CreateVeterinarianDto
{
    public string FullName { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public bool IsOnDuty { get; set; }
    public decimal ConsultationPrice { get; set; }
}

public class UpdateVeterinarianDto : CreateVeterinarianDto { }

public class VeterinarianResponseDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public bool IsOnDuty { get; set; }
    public decimal ConsultationPrice { get; set; }
}

// ---------- Medication (склад) ----------
public class CreateMedicationDto
{
    public string Name { get; set; } = string.Empty;
    public MedicationKind Kind { get; set; }
    public decimal UnitPrice { get; set; }
    public int QuantityInStock { get; set; }
    public int MinAgeMonths { get; set; }
    public bool IsAnnual { get; set; }
}

public class UpdateMedicationDto : CreateMedicationDto { }

public class MedicationResponseDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public MedicationKind Kind { get; set; }
    public decimal UnitPrice { get; set; }
    public int QuantityInStock { get; set; }
    public int MinAgeMonths { get; set; }
    public bool IsAnnual { get; set; }
}

// ---------- MedicalCardEntry ----------
public class CreateMedicalCardEntryDto
{
    public string PetId { get; set; } = string.Empty;
    public string VeterinarianId { get; set; } = string.Empty;
    public DateTime AppointmentTime { get; set; }
    public string? Complaint { get; set; }
}

public class UpdateMedicalCardEntryDto : CreateMedicalCardEntryDto
{
    public AppointmentStatus Status { get; set; }
    public string? Diagnosis { get; set; }
    public string? Recommendations { get; set; }
}

public class VaccinationResponseDto
{
    public string VaccineName { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public DateTime VaccinatedAt { get; set; }
    public DateTime? RevaccinationDate { get; set; }
}

public class BillLineDto
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
}

public class BillResponseDto
{
    public decimal ConsultationPrice { get; set; }
    public decimal ConsultationDiscount { get; set; }
    public decimal ProceduresCost { get; set; }
    public decimal MedicationsCost { get; set; }
    public decimal Total { get; set; }
    public List<BillLineDto> Procedures { get; set; } = new();
    public List<BillLineDto> Medications { get; set; } = new();
    public BillStatus Status { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTime? PaidAt { get; set; }
}

public class MedicalCardEntryResponseDto
{
    public string Id { get; set; } = string.Empty;
    public string PetId { get; set; } = string.Empty;
    public string VeterinarianId { get; set; } = string.Empty;
    public DateTime AppointmentTime { get; set; }
    public int DurationMinutes { get; set; }
    public AppointmentStatus Status { get; set; }
    public bool IsEmergency { get; set; }
    public string? Complaint { get; set; }
    public string? Diagnosis { get; set; }
    public string? Recommendations { get; set; }
    public VaccinationResponseDto? Vaccination { get; set; }
    public BillResponseDto? Bill { get; set; }
}
