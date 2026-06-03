namespace GVAL.CarLoc.Services;

public sealed class TablePager<T>
{
    public const int DefaultPageSize = 15;

    private List<T> _all = [];
    private int _pageIndex;

    public TablePager(int pageSize = DefaultPageSize)
    {
        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        PageSize = pageSize;
    }

    public int PageSize { get; }
    public int TotalCount => _all.Count;
    public int PageCount => TotalCount == 0 ? 1 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public int CurrentPage => _pageIndex + 1;
    public bool CanGoPrevious => _pageIndex > 0;
    public bool CanGoNext => _pageIndex < PageCount - 1;
    public IReadOnlyList<T> AllItems => _all;

    public void SetItems(IEnumerable<T> items)
    {
        _all = items.ToList();
        _pageIndex = 0;
    }

    public IReadOnlyList<T> GetCurrentPage() =>
        _all.Skip(_pageIndex * PageSize).Take(PageSize).ToList();

    public bool GoPrevious()
    {
        if (!CanGoPrevious)
            return false;
        _pageIndex--;
        return true;
    }

    public bool GoNext()
    {
        if (!CanGoNext)
            return false;
        _pageIndex++;
        return true;
    }

    public int FindIndex(Func<T, bool> match) => _all.FindIndex(x => match(x));

    public void GoToIndex(int itemIndex)
    {
        if (itemIndex < 0 || itemIndex >= TotalCount)
            return;
        _pageIndex = itemIndex / PageSize;
    }
}
