using myWebApi1.Models;

namespace myWebApi1.Repositories;

/// <summary>Узагальнений асинхронний CRUD-контракт для документів MongoDB.</summary>
public interface IRepository<T> where T : class, IEntity
{
    Task<List<T>> GetAllAsync();
    Task<T?> GetByIdAsync(string id);
    Task<T> CreateAsync(T entity);
    Task<bool> UpdateAsync(string id, T entity);
    Task<bool> DeleteAsync(string id);
}

public interface IPetRepository : IRepository<Pet>
{
    Task<Pet?> GetByMicrochipAsync(string microchipNumber);
}

public interface IVeterinarianRepository : IRepository<Veterinarian>
{
    Task<List<Veterinarian>> GetOnDutyAsync();
}

public interface IMedicalCardEntryRepository : IRepository<MedicalCardEntry>
{
    /// <summary>Активні (не скасовані) прийоми лікаря, що перетинаються з інтервалом [from; to).</summary>
    Task<List<MedicalCardEntry>> GetActiveByVeterinarianAsync(string veterinarianId, DateTime from, DateTime to);
    Task<List<MedicalCardEntry>> GetByPetAsync(string petId);

    /// <summary>Оплачені прийоми, рахунки яких оплачено в інтервалі [from; to).</summary>
    Task<List<MedicalCardEntry>> GetPaidAsync(DateTime from, DateTime to);
}

public interface IMedicationRepository : IRepository<Medication>
{
    Task<List<Medication>> GetByIdsAsync(IEnumerable<string> ids);

    /// <summary>Атомарно списує кількість зі складу, якщо залишку достатньо.</summary>
    Task<bool> TryWriteOffAsync(string medicationId, int quantity);

    /// <summary>Повертає кількість на склад (компенсація невдалого списання).</summary>
    Task RestockAsync(string medicationId, int quantity);
}

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByEmailAsync(string email);
}
