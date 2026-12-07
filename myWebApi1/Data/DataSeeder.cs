using Microsoft.Extensions.Options;
using MongoDB.Driver;
using myWebApi1.Models;
using myWebApi1.Repositories;
using myWebApi1.Services;
using myWebApi1.Settings;

namespace myWebApi1.Data;

/// <summary>Створює індекси та початкові дані (адміністратор, лікарі, склад), якщо колекції порожні.</summary>
public static class DataSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<IMongoDatabase>();

        await db.GetCollection<User>(CollectionNames.Users).Indexes.CreateOneAsync(
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(u => u.Email), new CreateIndexOptions { Unique = true }));
        await db.GetCollection<MedicalCardEntry>(CollectionNames.MedicalCardEntries).Indexes.CreateOneAsync(
            new CreateIndexModel<MedicalCardEntry>(Builders<MedicalCardEntry>.IndexKeys
                .Ascending(e => e.VeterinarianId).Ascending(e => e.AppointmentTime)));

        var users = sp.GetRequiredService<IUserRepository>();
        var admin = sp.GetRequiredService<IOptions<AdminSeedSettings>>().Value;
        if (!string.IsNullOrEmpty(admin.Email) && !string.IsNullOrEmpty(admin.Password) && await users.GetByEmailAsync(admin.Email) == null)
        {
            await users.CreateAsync(new User
            {
                Email = admin.Email.Trim().ToLowerInvariant(),
                PasswordHash = sp.GetRequiredService<IPasswordHasher>().Hash(admin.Password),
                Role = Roles.Admin
            });
        }

        var vets = sp.GetRequiredService<IVeterinarianRepository>();
        if ((await vets.GetAllAsync()).Count == 0)
        {
            await vets.CreateAsync(new Veterinarian { FullName = "Іван Петренко", Specialization = "Хірург", IsOnDuty = true, ConsultationPrice = 500m });
            await vets.CreateAsync(new Veterinarian { FullName = "Олена Коваль", Specialization = "Терапевт", IsOnDuty = false, ConsultationPrice = 450m });
            await vets.CreateAsync(new Veterinarian { FullName = "Марія Шевчук", Specialization = "Терапевт", IsOnDuty = true, ConsultationPrice = 400m });
        }

        var meds = sp.GetRequiredService<IMedicationRepository>();
        if ((await meds.GetAllAsync()).Count == 0)
        {
            await meds.CreateAsync(new Medication { Name = "Nobivac DHPPi (сказ, чума)", Kind = MedicationKind.Vaccine, UnitPrice = 350m, QuantityInStock = 20, MinAgeMonths = 2, IsAnnual = true });
            await meds.CreateAsync(new Medication { Name = "Rabisin (сказ)", Kind = MedicationKind.Vaccine, UnitPrice = 280m, QuantityInStock = 15, MinAgeMonths = 3, IsAnnual = true });
            await meds.CreateAsync(new Medication { Name = "Амоксицилін 250 мг", Kind = MedicationKind.Medicine, UnitPrice = 45m, QuantityInStock = 100 });
            await meds.CreateAsync(new Medication { Name = "Шприц одноразовий 5 мл", Kind = MedicationKind.Consumable, UnitPrice = 8m, QuantityInStock = 500 });
        }
    }
}
