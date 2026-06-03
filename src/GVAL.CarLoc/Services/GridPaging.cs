using System.Windows.Controls;
using GVAL.CarLoc.Controls;

namespace GVAL.CarLoc.Services;

public sealed class GridPaging<T>
{
    private readonly DataGrid _grid;
    private readonly TablePaginationBar _bar;
    private readonly TablePager<T> _pager;

    public GridPaging(DataGrid grid, TablePaginationBar bar, int pageSize = 15)
    {
        _grid = grid;
        _bar = bar;
        _pager = new TablePager<T>(pageSize);
        _bar.PrevClick += (_, _) =>
        {
            if (_pager.GoPrevious())
                ApplyPage(clearSelection: true);
        };
        _bar.NextClick += (_, _) =>
        {
            if (_pager.GoNext())
                ApplyPage(clearSelection: true);
        };
    }

    public IReadOnlyList<T> AllItems => _pager.AllItems;

    public void SetItems(IEnumerable<T> items, bool clearSelection = true)
    {
        _pager.SetItems(items);
        ApplyPage(clearSelection);
    }

    public void TrySelect(Func<T, bool> predicate)
    {
        var idx = _pager.FindIndex(predicate);
        if (idx < 0)
        {
            _grid.SelectedItem = null;
            return;
        }

        _pager.GoToIndex(idx);
        ApplyPage(clearSelection: false);
        _grid.SelectedItem = _pager.GetCurrentPage().FirstOrDefault(predicate);
    }

    private void ApplyPage(bool clearSelection)
    {
        if (clearSelection)
            _grid.SelectedItem = null;
        _grid.ItemsSource = _pager.GetCurrentPage();
        _bar.UpdateState(_pager.CurrentPage, _pager.PageCount, _pager.TotalCount,
            _pager.CanGoPrevious, _pager.CanGoNext, _pager.PageSize);
    }
}
