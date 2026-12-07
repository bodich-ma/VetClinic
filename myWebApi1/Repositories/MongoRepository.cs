using MongoDB.Bson;
using MongoDB.Driver;
using myWebApi1.Models;

namespace myWebApi1.Repositories;

/// <summary>Базова реалізація CRUD через IMongoCollection&lt;T&gt;.</summary>
public abstract class MongoRepository<T> : IRepository<T> where T : class, IEntity
{
    protected readonly IMongoCollection<T> Collection;

    protected MongoRepository(IMongoDatabase database, string collectionName)
    {
        Collection = database.GetCollection<T>(collectionName);
    }

    protected static FilterDefinition<T> ById(string id) => Builders<T>.Filter.Eq(e => e.Id, id);

    public async Task<List<T>> GetAllAsync() =>
        await Collection.Find(Builders<T>.Filter.Empty).ToListAsync();

    public async Task<T?> GetByIdAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        return await Collection.Find(ById(id)).FirstOrDefaultAsync();
    }

    public async Task<T> CreateAsync(T entity)
    {
        entity.Id = null; // MongoDB згенерує новий ObjectId
        await Collection.InsertOneAsync(entity);
        return entity;
    }

    public async Task<bool> UpdateAsync(string id, T entity)
    {
        if (!ObjectId.TryParse(id, out _)) return false;
        entity.Id = id;
        var result = await Collection.ReplaceOneAsync(ById(id), entity);
        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _)) return false;
        var result = await Collection.DeleteOneAsync(ById(id));
        return result.DeletedCount > 0;
    }
}

public class PetRepository : MongoRepository<Pet>, IPetRepository
{
    public PetRepository(IMongoDatabase db) : base(db, CollectionNames.Pets) { }

    public async Task<Pet?> GetByMicrochipAsync(string microchipNumber) =>
        await Collection.Find(p => p.MicrochipNumber == microchipNumber).FirstOrDefaultAsync();
}

public class VeterinarianRepository : MongoRepository<Veterinarian>, IVeterinarianRepository
{
    public VeterinarianRepository(IMongoDatabase db) : base(db, CollectionNames.Veterinarians) { }

    public async Task<List<Veterinarian>> GetOnDutyAsync() =>
        await Collection.Find(v => v.IsOnDuty).ToListAsync();
}

public class MedicalCardEntryRepository : MongoRepository<MedicalCardEntry>, IMedicalCardEntryRepository
{
    public MedicalCardEntryRepository(IMongoDatabase db) : base(db, CollectionNames.MedicalCardEntries) { }

    public async Task<List<MedicalCardEntry>> GetActiveByVeterinarianAsync(string veterinarianId, DateTime from, DateTime to)
    {
        // Прийом [t; t+30хв) перетинається з [from; to), якщо t < to і t > from - 30хв.
        var filter = Builders<MedicalCardEntry>.Filter.And(
            Builders<MedicalCardEntry>.Filter.Eq(e => e.VeterinarianId, veterinarianId),
            Builders<MedicalCardEntry>.Filter.Ne(e => e.Status, AppointmentStatus.Cancelled),
            Builders<MedicalCardEntry>.Filter.Gt(e => e.AppointmentTime, from.AddMinutes(-MedicalCardEntry.SlotMinutes)),
            Builders<MedicalCardEntry>.Filter.Lt(e => e.AppointmentTime, to));
        return await Collection.Find(filter).SortBy(e => e.AppointmentTime).ToListAsync();
    }

    public async Task<List<MedicalCardEntry>> GetByPetAsync(string petId) =>
        await Collection.Find(e => e.PetId == petId).SortByDescending(e => e.AppointmentTime).ToListAsync();

    public async Task<List<MedicalCardEntry>> GetPaidAsync(DateTime from, DateTime to) =>
        await Collection.Find(e => e.Status == AppointmentStatus.Paid && e.Bill!.PaidAt >= from && e.Bill.PaidAt < to).ToListAsync();
}

public class MedicationRepository : MongoRepository<Medication>, IMedicationRepository
{
    public MedicationRepository(IMongoDatabase db) : base(db, CollectionNames.Medications) { }

    public async Task<List<Medication>> GetByIdsAsync(IEnumerable<string> ids)
    {
        var valid = ids.Where(id => ObjectId.TryParse(id, out _)).Distinct().ToList();
        return await Collection.Find(Builders<Medication>.Filter.In(m => m.Id, valid)).ToListAsync();
    }

    public async Task<bool> TryWriteOffAsync(string medicationId, int quantity)
    {
        var filter = Builders<Medication>.Filter.And(
            ById(medicationId),
            Builders<Medication>.Filter.Gte(m => m.QuantityInStock, quantity));
        var update = Builders<Medication>.Update.Inc(m => m.QuantityInStock, -quantity);
        var result = await Collection.UpdateOneAsync(filter, update);
        return result.ModifiedCount > 0;
    }

    public async Task RestockAsync(string medicationId, int quantity) =>
        await Collection.UpdateOneAsync(ById(medicationId), Builders<Medication>.Update.Inc(m => m.QuantityInStock, quantity));
}

public class UserRepository : MongoRepository<User>, IUserRepository
{
    public UserRepository(IMongoDatabase db) : base(db, CollectionNames.Users) { }

    public async Task<User?> GetByEmailAsync(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return await Collection.Find(u => u.Email == normalized).FirstOrDefaultAsync();
    }
}
