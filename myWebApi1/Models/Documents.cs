using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace myWebApi1.Models;

/// <summary>Спільний контракт для всіх документів MongoDB.</summary>
public interface IEntity
{
    string? Id { get; set; }
}

/// <summary>Сталі назви колекцій MongoDB.</summary>
public static class CollectionNames
{
    public const string Pets = "pets";
    public const string Veterinarians = "veterinarians";
    public const string MedicalCardEntries = "medical_card_entries";
    public const string Medications = "medications";
    public const string Users = "users";
}

/// <summary>Домашня тварина (пацієнт) з електронним паспортом.</summary>
public class Pet : IEntity
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string Breed { get; set; } = string.Empty;
    public int AgeMonths { get; set; }
    public string? MicrochipNumber { get; set; }
    public PetCondition Condition { get; set; } = PetCondition.Normal;
    public VaccinationStatus VaccinationStatus { get; set; } = VaccinationStatus.None;

    /// <summary>Власник має соціальний паспорт або тварина — прихищена безпритульна.</summary>
    public bool IsSocialOrRescued { get; set; }

    /// <summary>Id користувача, який зареєстрував тварину.</summary>
    public string? OwnerUserId { get; set; }
}

/// <summary>Ветеринарний лікар.</summary>
public class Veterinarian : IEntity
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string FullName { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public bool IsOnDuty { get; set; }

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal ConsultationPrice { get; set; }
}

/// <summary>Позиція складу клініки: ліки, вакцини, одноразові матеріали.</summary>
public class Medication : IEntity
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string Name { get; set; } = string.Empty;
    public MedicationKind Kind { get; set; }

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal UnitPrice { get; set; }

    public int QuantityInStock { get; set; }

    /// <summary>Для вакцин: мінімальний вік тварини (міс.).</summary>
    public int MinAgeMonths { get; set; }

    /// <summary>Для вакцин: щорічна вакцина (ревакцинація через 1 рік).</summary>
    public bool IsAnnual { get; set; }
}

/// <summary>Запис медичної карти / прийом.</summary>
public class MedicalCardEntry : IEntity
{
    /// <summary>Тривалість резервованого слоту прийому, хв.</summary>
    public const int SlotMinutes = 30;

    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonRepresentation(BsonType.ObjectId)]
    public string PetId { get; set; } = string.Empty;

    [BsonRepresentation(BsonType.ObjectId)]
    public string VeterinarianId { get; set; } = string.Empty;

    public DateTime AppointmentTime { get; set; }
    public int DurationMinutes { get; set; } = 30;
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;
    public bool IsEmergency { get; set; }
    public string? Complaint { get; set; }

    public string? Diagnosis { get; set; }
    public string? Recommendations { get; set; }
    public VaccinationRecord? Vaccination { get; set; }

    public Bill? Bill { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class VaccinationRecord
{
    [BsonRepresentation(BsonType.ObjectId)]
    public string VaccineId { get; set; } = string.Empty;
    public string VaccineName { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public DateTime VaccinatedAt { get; set; }
    public DateTime? RevaccinationDate { get; set; }
}

public class Bill
{
    [BsonRepresentation(BsonType.Decimal128)] public decimal ConsultationPrice { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal ConsultationDiscount { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal ProceduresCost { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal MedicationsCost { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal Total { get; set; }
    public List<BillLine> Procedures { get; set; } = new();
    public List<BillLine> Medications { get; set; } = new();
    public BillStatus Status { get; set; } = BillStatus.Issued;
    public DateTime IssuedAt { get; set; }
    public DateTime? PaidAt { get; set; }
}

public class BillLine
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    [BsonRepresentation(BsonType.Decimal128)] public decimal UnitPrice { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal Amount { get; set; }
}

/// <summary>Користувач API. Пароль зберігається лише як хеш PBKDF2.</summary>
public class User : IEntity
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = Roles.User;

    /// <summary>SHA-256 хеш поточного refresh token (сам токен не зберігається).</summary>
    public string? RefreshTokenHash { get; set; }
    public DateTime? RefreshTokenExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
