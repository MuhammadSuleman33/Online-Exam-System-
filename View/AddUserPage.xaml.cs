using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class AddUserPage : ContentPage
{
    private readonly AddUserViewModel _vm;

    public AddUserPage(AddUserViewModel vm)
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
            await _vm.LoadDataAsync();
        });
    }
}