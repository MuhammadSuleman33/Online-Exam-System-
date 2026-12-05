using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class UsersMonitoringPage : ContentPage
{
    private readonly UsersMonitoringViewModel _vm;

    public UsersMonitoringPage(UsersMonitoringViewModel vm)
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
            await _vm.LoadTabAsync();
        });
    }
}