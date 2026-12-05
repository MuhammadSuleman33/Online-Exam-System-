using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class PaperDetailPage : ContentPage
{
    private readonly PaperDetailViewModel _vm;

    public PaperDetailPage(PaperDetailViewModel vm)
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