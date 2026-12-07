using AutoMapper;
using myWebApi1.DTOs;
using myWebApi1.Models;

namespace myWebApi1.Mapping;

/// <summary>Правила перетворення DTO ↔ моделі MongoDB.</summary>
public class MappingProfile : Profile
{
    public MappingProfile()
    {
        // Pet
        CreateMap<CreatePetDto, Pet>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.VaccinationStatus, o => o.Ignore())
            .ForMember(d => d.OwnerUserId, o => o.Ignore());
        CreateMap<UpdatePetDto, Pet>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.OwnerUserId, o => o.Ignore());
        CreateMap<Pet, PetResponseDto>();

        // Veterinarian
        CreateMap<CreateVeterinarianDto, Veterinarian>().ForMember(d => d.Id, o => o.Ignore());
        CreateMap<UpdateVeterinarianDto, Veterinarian>().ForMember(d => d.Id, o => o.Ignore());
        CreateMap<Veterinarian, VeterinarianResponseDto>();

        // Medication
        CreateMap<CreateMedicationDto, Medication>().ForMember(d => d.Id, o => o.Ignore());
        CreateMap<UpdateMedicationDto, Medication>().ForMember(d => d.Id, o => o.Ignore());
        CreateMap<Medication, MedicationResponseDto>();

        // MedicalCardEntry
        CreateMap<CreateMedicalCardEntryDto, MedicalCardEntry>()
            .ForMember(d => d.Id, o => o.Ignore());
        CreateMap<UpdateMedicalCardEntryDto, MedicalCardEntry>()
            .ForMember(d => d.Id, o => o.Ignore());
        CreateMap<MedicalCardEntry, MedicalCardEntryResponseDto>();
        CreateMap<VaccinationRecord, VaccinationResponseDto>();
        CreateMap<Bill, BillResponseDto>();
        CreateMap<BillLine, BillLineDto>();

        // Бізнес-операції
        CreateMap<ProcedureItemDto, BillLine>()
            .ForMember(d => d.Quantity, o => o.MapFrom(_ => 1))
            .ForMember(d => d.UnitPrice, o => o.MapFrom(s => s.Cost))
            .ForMember(d => d.Amount, o => o.MapFrom(s => s.Cost));

        // Auth
        CreateMap<User, UserResponseDto>();
    }
}
