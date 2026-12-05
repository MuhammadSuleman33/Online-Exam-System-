using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class DynamicDashboardPage : ContentPage
{
    private readonly DynamicDashboardViewModel _vm;

    public DynamicDashboardPage(DynamicDashboardViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await Task.Delay(100);
            await _vm.LoadDashboardAsync();
        });
    }
}