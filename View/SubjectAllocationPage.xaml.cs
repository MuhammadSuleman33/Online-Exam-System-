using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class SubjectAllocationPage : ContentPage
{
    private readonly SubjectAllocationViewModel _vm;

    public SubjectAllocationPage(SubjectAllocationViewModel vm)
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