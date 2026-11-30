using System.Security.Cryptography;
using Api.Validation;
using Contracts;
using Core.Abstractions;
using Core.Domain;

namespace Api.Endpoints;

public static class BookEndpoints
{
    public static void MapBooks(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/books").WithTags("Books");

        // GET /api/v1/books (пагінація, пошук, фільтр за автором, сортування)
        group.MapGet("/", (ICatalogStore store, string? search, string? author,
            string? sortBy, bool? sortDesc, int? page, int? pageSize) =>
        {
            var list = store.List();

            if (!string.IsNullOrWhiteSpace(author))
                list = list.Where(b => b.Author != null &&
                    b.Author.Contains(author, StringComparison.OrdinalIgnoreCase)).ToList();

            if (!string.IsNullOrWhiteSpace(search))
                list = list.Where(b =>
                    b.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    b.Isbn.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    (b.Author != null && b.Author.Contains(search, StringComparison.OrdinalIgnoreCase))).ToList();

            list = sortBy?.ToLowerInvariant() switch
            {
                "title" => sortDesc == true ? list.OrderByDescending(b => b.Title).ToList() : list.OrderBy(b => b.Title).ToList(),
                "year" => sortDesc == true ? list.OrderByDescending(b => b.Year).ToList() : list.OrderBy(b => b.Year).ToList(),
                "author" => sortDesc == true ? list.OrderByDescending(b => b.Author).ToList() : list.OrderBy(b => b.Author).ToList(),
                "copies" => sortDesc == true ? list.OrderByDescending(b => b.Quantity).ToList() : list.OrderBy(b => b.Quantity).ToList(),
                _ => list
            };

            if (page.HasValue || pageSize.HasValue)
            {
                int p = Math.Max(1, page.GetValueOrDefault(1));
                int ps = Math.Max(1, pageSize.GetValueOrDefault(20));
                var pagedItems = list.Skip((p - 1) * ps).Take(ps).Select(ToDto).ToList();
                return Results.Ok(new PagedResult<BookDto>(pagedItems, list.Count, p, ps));
            }

            return Results.Ok(list.Select(ToDto).ToList());
        });

        // GET /api/v1/books/low-stock?threshold=5
        group.MapGet("/low-stock", (ICatalogStore store, int? threshold) =>
        {
            int limit = threshold.GetValueOrDefault(5);
            return Results.Ok(store.List().Where(b => b.Quantity < limit).Select(ToDto).ToList());
        });

        // GET /api/v1/books/{id}
        group.MapGet("/{id}", (string id, ICatalogStore store) =>
            store.GetById(id) is { } found
                ? Results.Ok(ToDto(found))
                : Results.Problem(statusCode: 404, title: "Not Found", detail: $"Book {id} not found."));

        // POST /api/v1/books
        group.MapPost("/", (SaveBookRequest request, ICatalogStore store) =>
        {
            if (!request.TryValidate(out var errors))
                return Results.ValidationProblem(errors);

            var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
            var book = Book.Create(id, request.Isbn, request.Title, request.Year, request.Author, request.Unit, request.Genre);
            for (int i = 1; i <= request.Copies; i++)
                book.AddCopy($"BC-{id}-{i:D2}");
            store.Add(book);

            return Results.Created($"/api/v1/books/{book.Id}", ToDto(book));
        }).AddEndpointFilter<ValidationFilter<SaveBookRequest>>();

        // PUT /api/v1/books/{id}
        group.MapPut("/{id}", (string id, SaveBookRequest request, ICatalogStore store) =>
        {
            if (!request.TryValidate(out var errors))
                return Results.ValidationProblem(errors);

            if (store.GetById(id) is null)
                return Results.Problem(statusCode: 404, title: "Not Found", detail: $"Book {id} not found.");

            var replacement = Book.Create(id, request.Isbn, request.Title, request.Year, request.Author, request.Unit, request.Genre);
            for (int i = 1; i <= request.Copies; i++)
                replacement.AddCopy($"BC-{id}-{i:D2}");
            store.Update(replacement);

            return Results.Ok(ToDto(replacement));
        }).AddEndpointFilter<ValidationFilter<SaveBookRequest>>();

        // DELETE /api/v1/books/{id}
        group.MapDelete("/{id}", (string id, ICatalogStore store) =>
            store.Remove(id)
                ? Results.NoContent()
                : Results.Problem(statusCode: 404, title: "Not Found", detail: $"Book {id} not found."));
    }

    private static BookDto ToDto(Book b) =>
        new(b.Id, b.Isbn, b.Title, b.Year, b.Author, b.Copies.Count, b.Unit, b.Genre);
}
