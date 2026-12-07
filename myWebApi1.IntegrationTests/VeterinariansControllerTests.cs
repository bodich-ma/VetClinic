using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using MongoDB.Driver;
using myWebApi1.DTOs;
using myWebApi1.Models;

namespace myWebApi1.IntegrationTests;

/// <summary>HttpClient → VeterinariansController → VeterinarianService → VeterinarianRepository → MongoDB.</summary>
public class VeterinariansControllerTests(ClinicApiFactory factory) : IClassFixture<ClinicApiFactory>, IAsyncLifetime
{
    private const string Url = "/api/veterinarians";
    private const string MissingId = "000000000000000000000000";
    private readonly HttpClient _client = factory.CreateClient();

    // Виконується перед кожним тестом
    public async Task InitializeAsync()
    {
        await factory.ResetDatabaseAsync();
        await LoginAsync("admin@vetclinic.local", "Admin123!");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ---------- GET ----------
    [Fact]
    public async Task GetAll_SeededDatabase_ReturnsOkAndAllVeterinarians()
    {
        // Act
        var response = await _client.GetAsync(Url);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var vets = await response.Content.ReadFromJsonAsync<List<VeterinarianResponseDto>>();
        Assert.Equal(3, vets!.Count);
    }

    [Fact]
    public async Task GetById_ExistingId_ReturnsOkAndVeterinarian()
    {
        // Arrange
        var expected = await factory.Veterinarians.Find(v => v.FullName == "Іван Петренко").SingleAsync();

        // Act
        var response = await _client.GetAsync($"{Url}/{expected.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var vet = await response.Content.ReadFromJsonAsync<VeterinarianResponseDto>();
        Assert.Equal(expected.Id, vet!.Id);
        Assert.Equal(500m, vet.ConsultationPrice);
    }

    [Theory]
    [InlineData(MissingId)]
    [InlineData("not-an-object-id")]
    public async Task GetById_MissingId_ReturnsNotFound(string id)
    {
        var response = await _client.GetAsync($"{Url}/{id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- POST ----------
    [Fact]
    public async Task Create_ValidDto_ReturnsCreatedAndSavesDocument()
    {
        // Act
        var response = await _client.PostAsJsonAsync(Url, CreateDto());

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<VeterinarianResponseDto>();
        Assert.EndsWith($"{Url}/{created!.Id}", response.Headers.Location!.ToString());

        var saved = await factory.Veterinarians.Find(v => v.Id == created.Id).SingleAsync();
        Assert.Equal("Анна Бойко", saved.FullName);
        Assert.Equal(620.50m, saved.ConsultationPrice);
    }

    [Theory]
    [InlineData("", "Хірург", 100)]
    [InlineData("Анна Бойко", "", 100)]
    [InlineData("Анна Бойко", "Хірург", -1)]
    public async Task Create_InvalidDto_ReturnsBadRequestAndSavesNothing(string name, string specialization, decimal price)
    {
        // Arrange
        var dto = new CreateVeterinarianDto { FullName = name, Specialization = specialization, ConsultationPrice = price };

        // Act
        var response = await _client.PostAsJsonAsync(Url, dto);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(3, await CountAsync());
    }

    // ---------- PUT ----------
    [Fact]
    public async Task Update_ExistingId_ReturnsOkAndUpdatesDocument()
    {
        // Arrange
        var id = (await factory.Veterinarians.Find(v => !v.IsOnDuty).FirstAsync()).Id;

        // Act
        var response = await _client.PutAsJsonAsync($"{Url}/{id}", CreateDto());

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await factory.Veterinarians.Find(v => v.Id == id).SingleAsync();
        Assert.Equal("Анна Бойко", saved.FullName);
        Assert.True(saved.IsOnDuty);
        Assert.Equal(3, await CountAsync());
    }

    [Fact]
    public async Task Update_MissingId_ReturnsNotFound()
    {
        var response = await _client.PutAsJsonAsync($"{Url}/{MissingId}", CreateDto());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_InvalidDto_ReturnsBadRequestAndKeepsDocument()
    {
        // Arrange
        var vet = await factory.Veterinarians.Find(v => v.IsOnDuty).FirstAsync();
        var dto = CreateDto();
        dto.ConsultationPrice = -5;

        // Act
        var response = await _client.PutAsJsonAsync($"{Url}/{vet.Id}", dto);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var saved = await factory.Veterinarians.Find(v => v.Id == vet.Id).SingleAsync();
        Assert.Equal(vet.ConsultationPrice, saved.ConsultationPrice);
    }

    // ---------- DELETE ----------
    [Fact]
    public async Task Delete_ExistingId_ReturnsNoContentAndRemovesDocument()
    {
        // Arrange
        var id = (await factory.Veterinarians.Find(v => v.IsOnDuty).FirstAsync()).Id;

        // Act
        var response = await _client.DeleteAsync($"{Url}/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(await factory.Veterinarians.Find(v => v.Id == id).AnyAsync());
    }

    [Fact]
    public async Task Delete_MissingId_ReturnsNotFound()
    {
        var response = await _client.DeleteAsync($"{Url}/{MissingId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(3, await CountAsync());
    }

    // ---------- Авторизація ----------
    [Fact]
    public async Task GetAll_WithoutToken_ReturnsUnauthorized()
    {
        // Arrange
        _client.DefaultRequestHeaders.Authorization = null;

        // Act
        var response = await _client.GetAsync(Url);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_UserRole_ReturnsForbiddenAndSavesNothing()
    {
        // Arrange
        var user = new RegisterUserDto { Email = "user@test.local", Password = "User1234" };
        (await _client.PostAsJsonAsync("/api/auth/register", user)).EnsureSuccessStatusCode();
        await LoginAsync(user.Email, user.Password);

        // Act
        var response = await _client.PostAsJsonAsync(Url, CreateDto());

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(3, await CountAsync());
    }

    // ---------- Допоміжні методи ----------
    private static CreateVeterinarianDto CreateDto() => new()
    {
        FullName = "Анна Бойко", Specialization = "Дерматолог", IsOnDuty = true, ConsultationPrice = 620.50m
    };

    private Task<long> CountAsync() => factory.Veterinarians.CountDocumentsAsync(FilterDefinition<Veterinarian>.Empty);

    private async Task LoginAsync(string email, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginDto { Email = email, Password = password });
        response.EnsureSuccessStatusCode();
        var tokens = await response.Content.ReadFromJsonAsync<TokenResponseDto>();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
    }
}
