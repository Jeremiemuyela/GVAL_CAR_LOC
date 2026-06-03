using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc.Views;

public partial class HistoryView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly SessionService _session;
    private readonly GridPaging<RentalHistoryRow> _gridPaging;

    public HistoryView(IServiceProvider services)
    {
        _services = services;
        _session = services.GetRequiredService<SessionService>();
        InitializeComponent();
        _gridPaging = new GridPaging<RentalHistoryRow>(HistoryGrid, HistoryGridPager);
        if (!_session.IsAdmin)
            HistoryIntroText.Text = "Vos locations clôturées (créées ou facturées par vous).";

        Loaded += async (_, _) => await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        int? restrict = _session.IsAdmin ? null : _session.CurrentUser?.Id;
        var rows = await RentalHistoryBuilder.BuildAsync(
            db,
            restrictToUserId: restrict,
            closedFrom: ClosedFromPicker.SelectedDate?.Date,
            closedTo: ClosedToPicker.SelectedDate?.Date,
            search: string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text.Trim());
        if (!ViewAsync.StillHere(this))
            return;

        _gridPaging.SetItems(rows);
        HistoryEmptyState.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void ApplyFilter_Click(object sender, RoutedEventArgs e) => await ReloadAsync();

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded)
            return;
        await ReloadAsync();
    }

    private async void ResetFilter_Click(object sender, RoutedEventArgs e)
    {
        ClosedFromPicker.SelectedDate = null;
        ClosedToPicker.SelectedDate = null;
        SearchBox.Clear();
        await ReloadAsync();
    }
}
