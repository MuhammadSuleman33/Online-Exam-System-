using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class CompileResultPage : ContentPage
{
    private readonly CompileResultViewModel _vm;

    public CompileResultPage(CompileResultViewModel vm)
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
            await _vm.LoadLookupsAsync();
        });
    }
}