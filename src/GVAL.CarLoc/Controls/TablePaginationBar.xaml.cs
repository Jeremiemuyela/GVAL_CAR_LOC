using System.Windows;

namespace GVAL.CarLoc.Controls;

public partial class TablePaginationBar
{
    public event EventHandler? PrevClick;
    public event EventHandler? NextClick;

    public TablePaginationBar()
    {
        InitializeComponent();
        PrevButton.Click += (_, _) => PrevClick?.Invoke(this, EventArgs.Empty);
        NextButton.Click += (_, _) => NextClick?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateState(int currentPage, int pageCount, int totalCount, bool canPrev, bool canNext, int pageSize)
    {
        if (totalCount <= pageSize)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        Visibility = Visibility.Visible;
        InfoText.Text = $"Page {currentPage} / {pageCount} · {totalCount} ligne(s)";
        PrevButton.IsEnabled = canPrev;
        NextButton.IsEnabled = canNext;
    }
}
