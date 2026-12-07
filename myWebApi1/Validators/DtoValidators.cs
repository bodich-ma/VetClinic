using FluentValidation;
using MongoDB.Bson;
using myWebApi1.DTOs;
using myWebApi1.Models;

namespace myWebApi1.Validators;

internal static class RuleExtensions
{
    public static IRuleBuilderOptions<T, string> MustBeObjectId<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Must(id => ObjectId.TryParse(id, out _)).WithMessage("'{PropertyName}' має бути коректним ObjectId (24 hex-символи).");
}

/// <summary>Електронний паспорт: вид, порода, вік обов'язкові; мікрочип — 15 цифр, якщо вказаний.</summary>
public class CreatePetDtoValidator : AbstractValidator<CreatePetDto>
{
    public CreatePetDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Кличка тварини обов'язкова.");
        RuleFor(x => x.OwnerName).NotEmpty().WithMessage("Ім'я власника обов'язкове.");
        RuleFor(x => x.Species).NotEmpty().WithMessage("Паспорт: вид тварини обов'язковий.");
        RuleFor(x => x.Breed).NotEmpty().WithMessage("Паспорт: порода обов'язкова.");
        RuleFor(x => x.AgeMonths).InclusiveBetween(0, 600).WithMessage("Паспорт: вік має бути в межах 0–600 місяців.");
        RuleFor(x => x.MicrochipNumber)
            .Matches(@"^\d{15}$")
            .When(x => !string.IsNullOrEmpty(x.MicrochipNumber))
            .WithMessage("Номер мікрочипа повинен містити рівно 15 цифр (ISO 11784).");
        RuleFor(x => x.Condition).IsInEnum();
    }
}

public class UpdatePetDtoValidator : AbstractValidator<UpdatePetDto>
{
    public UpdatePetDtoValidator()
    {
        Include(new CreatePetDtoValidator());
        RuleFor(x => x.VaccinationStatus).IsInEnum();
    }
}

public class CreateVeterinarianDtoValidator : AbstractValidator<CreateVeterinarianDto>
{
    public CreateVeterinarianDtoValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(3).WithMessage("ПІБ лікаря занадто коротке.");
        RuleFor(x => x.Specialization).NotEmpty().WithMessage("Спеціалізація обов'язкова.");
        RuleFor(x => x.ConsultationPrice).GreaterThanOrEqualTo(0).WithMessage("Ціна консультації не може бути від'ємною.");
    }
}

public class UpdateVeterinarianDtoValidator : AbstractValidator<UpdateVeterinarianDto>
{
    public UpdateVeterinarianDtoValidator() => Include(new CreateVeterinarianDtoValidator());
}

public class CreateMedicationDtoValidator : AbstractValidator<CreateMedicationDto>
{
    public CreateMedicationDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty();
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.QuantityInStock).GreaterThanOrEqualTo(0).WithMessage("Залишок на складі не може бути від'ємним.");
        RuleFor(x => x.MinAgeMonths).GreaterThanOrEqualTo(0);
    }
}

public class UpdateMedicationDtoValidator : AbstractValidator<UpdateMedicationDto>
{
    public UpdateMedicationDtoValidator() => Include(new CreateMedicationDtoValidator());
}

public class CreateMedicalCardEntryDtoValidator : AbstractValidator<CreateMedicalCardEntryDto>
{
    public CreateMedicalCardEntryDtoValidator()
    {
        RuleFor(x => x.PetId).MustBeObjectId();
        RuleFor(x => x.VeterinarianId).MustBeObjectId();
        RuleFor(x => x.AppointmentTime).NotEmpty();
    }
}

public class UpdateMedicalCardEntryDtoValidator : AbstractValidator<UpdateMedicalCardEntryDto>
{
    public UpdateMedicalCardEntryDtoValidator()
    {
        Include(new CreateMedicalCardEntryDtoValidator());
        RuleFor(x => x.Status).IsInEnum();
    }
}

// ---------- Бізнес-операції ----------
public class RegisterAppointmentRequestDtoValidator : AbstractValidator<RegisterAppointmentRequestDto>
{
    public RegisterAppointmentRequestDtoValidator()
    {
        RuleFor(x => x.Pet).NotNull().SetValidator(new CreatePetDtoValidator());
        RuleFor(x => x.VeterinarianId).MustBeObjectId();
        RuleFor(x => x.RequestedTime)
            .NotNull()
            .When(x => x.Pet is { Condition: PetCondition.Normal })
            .WithMessage("Для планового прийому необхідно вказати бажаний час (RequestedTime).");
    }
}

public class ExaminationRequestDtoValidator : AbstractValidator<ExaminationRequestDto>
{
    public ExaminationRequestDtoValidator()
    {
        RuleFor(x => x.Diagnosis).NotEmpty().WithMessage("Діагноз обов'язковий.");
        RuleFor(x => x.VaccineId!)
            .MustBeObjectId()
            .When(x => !string.IsNullOrEmpty(x.VaccineId));
        RuleFor(x => x.VaccineSerialNumber)
            .NotEmpty()
            .When(x => !string.IsNullOrEmpty(x.VaccineId))
            .WithMessage("Під час вакцинації потрібно зафіксувати серійний номер вакцини.");
    }
}

public class GenerateInvoiceRequestDtoValidator : AbstractValidator<GenerateInvoiceRequestDto>
{
    public GenerateInvoiceRequestDtoValidator()
    {
        RuleFor(x => x.Procedures).NotNull();
        RuleFor(x => x.Medications).NotNull();
        RuleForEach(x => x.Procedures).ChildRules(p =>
        {
            p.RuleFor(i => i.Name).NotEmpty();
            p.RuleFor(i => i.Cost).GreaterThanOrEqualTo(0).WithMessage("Вартість процедури не може бути від'ємною.");
        });
        RuleForEach(x => x.Medications).ChildRules(m =>
        {
            m.RuleFor(i => i.MedicationId).MustBeObjectId();
            m.RuleFor(i => i.Quantity).GreaterThan(0).WithMessage("Кількість медикаменту має бути більшою за 0.");
        });
    }
}

// ---------- Auth ----------
public class RegisterUserDtoValidator : AbstractValidator<RegisterUserDto>
{
    public RegisterUserDtoValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8)
            .Matches("[A-Za-z]").Matches("[0-9]")
            .WithMessage("Пароль: мінімум 8 символів, літери та цифри.");
    }
}

public class LoginDtoValidator : AbstractValidator<LoginDto>
{
    public LoginDtoValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class RefreshTokenRequestDtoValidator : AbstractValidator<RefreshTokenRequestDto>
{
    public RefreshTokenRequestDtoValidator()
    {
        RuleFor(x => x.AccessToken).NotEmpty();
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}
