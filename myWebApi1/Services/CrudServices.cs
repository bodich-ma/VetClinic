using AutoMapper;
using myWebApi1.DTOs;
using myWebApi1.Exceptions;
using myWebApi1.Models;
using myWebApi1.Repositories;

namespace myWebApi1.Services;

/// <summary>Узагальнений CRUD-сервіс: DTO → модель (AutoMapper) → репозиторій → response DTO.</summary>
public interface ICrudService<TCreate, TUpdate, TResponse>
{
    Task<List<TResponse>> GetAllAsync();
    Task<TResponse> GetByIdAsync(string id);
    Task<TResponse> CreateAsync(TCreate dto);
    Task<TResponse> UpdateAsync(string id, TUpdate dto);
    Task DeleteAsync(string id);
}

public abstract class CrudService<TEntity, TCreate, TUpdate, TResponse> : ICrudService<TCreate, TUpdate, TResponse>
    where TEntity : class, IEntity
{
    protected readonly IRepository<TEntity> Repository;
    protected readonly IMapper Mapper;
    protected abstract string EntityName { get; }

    protected CrudService(IRepository<TEntity> repository, IMapper mapper)
    {
        Repository = repository;
        Mapper = mapper;
    }

    public async Task<List<TResponse>> GetAllAsync() =>
        Mapper.Map<List<TResponse>>(await Repository.GetAllAsync());

    public async Task<TResponse> GetByIdAsync(string id) =>
        Mapper.Map<TResponse>(await LoadAsync(id));

    public virtual async Task<TResponse> CreateAsync(TCreate dto)
    {
        var entity = Mapper.Map<TEntity>(dto);
        await ValidateBeforeSaveAsync(entity, isNew: true);
        await Repository.CreateAsync(entity);
        return Mapper.Map<TResponse>(entity);
    }

    public virtual async Task<TResponse> UpdateAsync(string id, TUpdate dto)
    {
        var entity = await LoadAsync(id);
        Mapper.Map(dto, entity); // оновлює лише поля з DTO, решта (історія, рахунок) зберігається
        await ValidateBeforeSaveAsync(entity, isNew: false);
        await Repository.UpdateAsync(id, entity);
        return Mapper.Map<TResponse>(entity);
    }

    public async Task DeleteAsync(string id)
    {
        if (!await Repository.DeleteAsync(id))
            throw new NotFoundException(EntityName, id);
    }

    protected async Task<TEntity> LoadAsync(string id) =>
        await Repository.GetByIdAsync(id) ?? throw new NotFoundException(EntityName, id);

    /// <summary>Додаткові перевірки цілісності перед збереженням (за потреби).</summary>
    protected virtual Task ValidateBeforeSaveAsync(TEntity entity, bool isNew) => Task.CompletedTask;
}

// ---------- Pet ----------
public interface IPetService : ICrudService<CreatePetDto, UpdatePetDto, PetResponseDto> { }

public class PetService : CrudService<Pet, CreatePetDto, UpdatePetDto, PetResponseDto>, IPetService
{
    private readonly IPetRepository _pets;
    protected override string EntityName => "Тварину";

    public PetService(IPetRepository pets, IMapper mapper) : base(pets, mapper) => _pets = pets;

    protected override async Task ValidateBeforeSaveAsync(Pet entity, bool isNew)
    {
        if (string.IsNullOrEmpty(entity.MicrochipNumber)) return;
        var existing = await _pets.GetByMicrochipAsync(entity.MicrochipNumber);
        if (existing != null && existing.Id != entity.Id)
            throw new BusinessRuleException($"Тварина з мікрочипом {entity.MicrochipNumber} вже зареєстрована.");
    }
}

// ---------- Veterinarian ----------
public interface IVeterinarianService : ICrudService<CreateVeterinarianDto, UpdateVeterinarianDto, VeterinarianResponseDto> { }

public class VeterinarianService : CrudService<Veterinarian, CreateVeterinarianDto, UpdateVeterinarianDto, VeterinarianResponseDto>, IVeterinarianService
{
    protected override string EntityName => "Ветеринара";
    public VeterinarianService(IVeterinarianRepository vets, IMapper mapper) : base(vets, mapper) { }
}

// ---------- Medication ----------
public interface IMedicationService : ICrudService<CreateMedicationDto, UpdateMedicationDto, MedicationResponseDto> { }

public class MedicationService : CrudService<Medication, CreateMedicationDto, UpdateMedicationDto, MedicationResponseDto>, IMedicationService
{
    protected override string EntityName => "Медикамент";
    public MedicationService(IMedicationRepository meds, IMapper mapper) : base(meds, mapper) { }
}

// ---------- MedicalCardEntry ----------
public interface IMedicalCardEntryService : ICrudService<CreateMedicalCardEntryDto, UpdateMedicalCardEntryDto, MedicalCardEntryResponseDto>
{
    Task<List<MedicalCardEntryResponseDto>> GetByPetAsync(string petId);
}

public class MedicalCardEntryService
    : CrudService<MedicalCardEntry, CreateMedicalCardEntryDto, UpdateMedicalCardEntryDto, MedicalCardEntryResponseDto>, IMedicalCardEntryService
{
    private readonly IMedicalCardEntryRepository _entries;
    private readonly IPetRepository _pets;
    private readonly IVeterinarianRepository _vets;
    protected override string EntityName => "Запис медичної карти";

    public MedicalCardEntryService(IMedicalCardEntryRepository entries, IPetRepository pets,
        IVeterinarianRepository vets, IMapper mapper) : base(entries, mapper)
    {
        _entries = entries;
        _pets = pets;
        _vets = vets;
    }

    public async Task<List<MedicalCardEntryResponseDto>> GetByPetAsync(string petId)
    {
        _ = await _pets.GetByIdAsync(petId) ?? throw new NotFoundException("Тварину", petId);
        return Mapper.Map<List<MedicalCardEntryResponseDto>>(await _entries.GetByPetAsync(petId));
    }

    protected override async Task ValidateBeforeSaveAsync(MedicalCardEntry entity, bool isNew)
    {
        // Посилальна цілісність: тварина та лікар мають існувати.
        _ = await _pets.GetByIdAsync(entity.PetId) ?? throw new NotFoundException("Тварину", entity.PetId);
        _ = await _vets.GetByIdAsync(entity.VeterinarianId) ?? throw new NotFoundException("Ветеринара", entity.VeterinarianId);
        entity.AppointmentTime = entity.AppointmentTime.ToUniversalTime();
    }
}
