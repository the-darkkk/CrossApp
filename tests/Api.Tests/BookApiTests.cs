using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Contracts;
using Core;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

public class BookApiTests : IClassFixture<TestWebApplicationFactory>
{
    private readonly TestWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public BookApiTests(TestWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private static string GenerateIsbn() =>
        $"978-{Random.Shared.Next(100, 999)}-{Random.Shared.Next(10000, 99999)}-{Random.Shared.Next(0, 9)}";

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("ok", body);
    }

    [Fact]
    public async Task Post_ValidBook_Returns201Created_AndGetByLocation_Returns200Ok()
    {
        var isbn = GenerateIsbn();
        var request = new SaveBookRequest(isbn, "Нова тестова книга", 2023, "Тестовий Автор", 3);

        var postResponse = await _client.PostAsJsonAsync("/api/v1/books", request);
        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);

        var location = postResponse.Headers.Location;
        Assert.NotNull(location);

        var created = await postResponse.Content.ReadFromJsonAsync<BookDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(request.Isbn, created.Isbn);
        Assert.Equal(request.Title, created.Title);
        Assert.Equal(request.Year, created.Year);
        Assert.Equal(request.Author, created.Author);
        Assert.Equal(request.Copies, created.Copies);

        var getResponse = await _client.GetAsync(location);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var fetched = await getResponse.Content.ReadFromJsonAsync<BookDto>(JsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched.Id);
        Assert.Equal(created.Title, fetched.Title);
    }

    [Fact]
    public async Task Post_DuplicateIsbn_Returns409Conflict_WithProblemDetails()
    {
        // 978-0-13-235088-4 вже є в початкових даних (Clean Code)
        var duplicate = new SaveBookRequest("978-0-13-235088-4", "Дублікат Clean Code", 2024, "Інший Автор", 1);

        var response = await _client.PostAsJsonAsync("/api/v1/books", duplicate);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Domain Rule Conflict", body);
    }

    [Fact]
    public async Task Post_InvalidBook_Returns400BadRequest_WithProblemDetails()
    {
        // Невалідний запит: порожні isbn та назва, від'ємна кількість примірників, некоректний рік
        var request = new SaveBookRequest("", "", 1200, null, -1);

        var response = await _client.PostAsJsonAsync("/api/v1/books", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("errors", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Get_NonExistentBook_Returns404NotFound()
    {
        var response = await _client.GetAsync("/api/v1/books/non-existent-book-999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_ExistingBook_UpdatesAndReturns200Ok()
    {
        var isbn = GenerateIsbn();
        var createReq = new SaveBookRequest(isbn, "Книга для оновлення", 2020, "Автор 2", 2);
        var postResponse = await _client.PostAsJsonAsync("/api/v1/books", createReq);
        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);
        var created = await postResponse.Content.ReadFromJsonAsync<BookDto>(JsonOptions);
        Assert.NotNull(created);

        var updateReq = new SaveBookRequest(isbn, "Оновлена назва книги", 2021, "Автор 2", 5);
        var putResponse = await _client.PutAsJsonAsync($"/api/v1/books/{created.Id}", updateReq);
        Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);

        var updated = await putResponse.Content.ReadFromJsonAsync<BookDto>(JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal("Оновлена назва книги", updated.Title);
        Assert.Equal(2021, updated.Year);
        Assert.Equal(5, updated.Copies);
    }

    [Fact]
    public async Task Put_NonExistentBook_Returns404NotFound()
    {
        var updateReq = new SaveBookRequest(GenerateIsbn(), "Невідома книга", 2020, "Автор", 1);
        var response = await _client.PutAsJsonAsync("/api/v1/books/no-such-id-404", updateReq);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_InvalidBook_Returns400BadRequest()
    {
        var isbn = GenerateIsbn();
        var createReq = new SaveBookRequest(isbn, "Книга для перевірки валідації", 2020, "Автор 3", 1);
        var postResponse = await _client.PostAsJsonAsync("/api/v1/books", createReq);
        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);
        var created = await postResponse.Content.ReadFromJsonAsync<BookDto>(JsonOptions);
        Assert.NotNull(created);

        var invalidUpdate = new SaveBookRequest("", "", 1000, null, -5);
        var putResponse = await _client.PutAsJsonAsync($"/api/v1/books/{created.Id}", invalidUpdate);
        Assert.Equal(HttpStatusCode.BadRequest, putResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_ExistingBook_Returns204NoContent_AndSubsequentGetReturns404()
    {
        var isbn = GenerateIsbn();
        var createReq = new SaveBookRequest(isbn, "Книга для видалення", 2022, "Автор 4", 1);
        var postResponse = await _client.PostAsJsonAsync("/api/v1/books", createReq);
        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);
        var created = await postResponse.Content.ReadFromJsonAsync<BookDto>(JsonOptions);
        Assert.NotNull(created);

        var delResponse = await _client.DeleteAsync($"/api/v1/books/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delResponse.StatusCode);

        var getResponse = await _client.GetAsync($"/api/v1/books/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_NonExistentBook_Returns404NotFound()
    {
        var response = await _client.DeleteAsync("/api/v1/books/no-such-book-to-del");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithPagination_ReturnsPagedResult()
    {
        var response = await _client.GetAsync("/api/v1/books?page=1&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var paged = await response.Content.ReadFromJsonAsync<PagedResult<BookDto>>(JsonOptions);
        Assert.NotNull(paged);
        Assert.Equal(1, paged.Page);
        Assert.Equal(2, paged.PageSize);
        Assert.True(paged.Total > 0);
        Assert.True(paged.Items.Count <= 2);
    }

    [Fact]
    public async Task Get_WithAuthorFilter_ReturnsFiltered()
    {
        var response = await _client.GetAsync("/api/v1/books?author=Martin");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var items = await response.Content.ReadFromJsonAsync<List<BookDto>>(JsonOptions);
        Assert.NotNull(items);
        Assert.NotEmpty(items);
        Assert.All(items, b => Assert.Contains("Martin", b.Author, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Get_WithSearch_ReturnsMatchingBooks()
    {
        var response = await _client.GetAsync("/api/v1/books?search=Code");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var items = await response.Content.ReadFromJsonAsync<List<BookDto>>(JsonOptions);
        Assert.NotNull(items);
    }

    [Fact]
    public async Task LowStock_ReturnsBooksWithFewCopies()
    {
        var response = await _client.GetAsync("/api/v1/books/low-stock?threshold=5");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var items = await response.Content.ReadFromJsonAsync<List<BookDto>>(JsonOptions);
        Assert.NotNull(items);
        Assert.All(items, b => Assert.True(b.Copies < 5));
    }

    [Fact]
    public async Task Post_WhenDomainConflictOccurs_Returns409Conflict()
    {
        var clientWithConflict = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddScoped<ICatalogStore, ConflictCatalogStore>();
            });
        }).CreateClient();

        var request = new SaveBookRequest(GenerateIsbn(), "Конфліктна книга", 2021, "Автор", 1);
        var response = await clientWithConflict.PostAsJsonAsync("/api/v1/books", request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Domain Rule Conflict", body);
        Assert.Contains("Конфлікт бізнес-правила", body);
    }

    private sealed class ConflictCatalogStore : ICatalogStore
    {
        public IReadOnlyList<Book> List() => [];
        public Book? GetById(string id) => null;
        public void Add(Book item) => throw new DomainException("Конфлікт бізнес-правила: дублікат сутності книги");
        public void Update(Book item) => throw new DomainException("Конфлікт бізнес-правила при оновленні");
        public bool Remove(string id) => false;
        public IReadOnlyList<Book> Search(Func<Book, bool> predicate) => [];
        public IReadOnlyList<Book> GetLowStock(int threshold = 5) => [];
    }
}
