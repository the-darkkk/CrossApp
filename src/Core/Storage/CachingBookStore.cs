using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

/// <summary>
/// Декоратор, який кешує результат List() та GetById() до наступної мутації.
/// </summary>
[Obsolete("Не використовується в поточній конфігурації DI. Лишається як референс патерну Decorator.")]
public sealed class CachingBookStore(IBookStore inner) : IBookStore
{
    private readonly IBookStore _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private IReadOnlyList<Book>? _listCache;

    /// <summary>
    /// Повертає кешований список або делегує до внутрішнього сховища.
    /// </summary>
    public IReadOnlyList<Book> List()
    {
        _listCache ??= _inner.List();
        return _listCache;
    }

    /// <summary>
    /// Делегує пошук за id до внутрішнього сховища.
    /// </summary>
    public Book? GetById(string id) => _inner.GetById(id);

    /// <summary>
    /// Додає книгу через внутрішнє сховище та інвалідує кеш.
    /// </summary>
    public void Add(Book item)
    {
        _inner.Add(item);
        _listCache = null;
    }

    /// <summary>
    /// Оновлює книгу через внутрішнє сховище та інвалідує кеш.
    /// </summary>
    public void Update(Book item)
    {
        _inner.Update(item);
        _listCache = null;
    }

    /// <summary>
    /// Видаляє книгу через внутрішнє сховище та інвалідує кеш.
    /// </summary>
    public bool Remove(string id)
    {
        bool removed = _inner.Remove(id);
        if (removed) _listCache = null;
        return removed;
    }

    /// <summary>
    /// Додаткове завдання 2: Пошук з предикатом.
    /// </summary>
    public IReadOnlyList<Book> Search(Func<Book, bool> predicate) =>
        _inner.Search(predicate);
}
