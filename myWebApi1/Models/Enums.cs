namespace myWebApi1.Models;

/// <summary>Стан запису медичної карти (прийому).</summary>
public enum AppointmentStatus
{
    Scheduled,
    InProgress,
    Completed,
    Paid,
    Cancelled
}

/// <summary>Стан тварини. Emergency — небезпечний стан, прийом позачергово.</summary>
public enum PetCondition
{
    Normal,
    Emergency
}

public enum VaccinationStatus
{
    None,
    UpToDate,
    NeedsRevaccination
}

public enum BillStatus
{
    Issued,
    Paid
}

public enum MedicationKind
{
    Medicine,
    Vaccine,
    Consumable
}

public static class Roles
{
    public const string User = "User";
    public const string Admin = "Admin";
}
