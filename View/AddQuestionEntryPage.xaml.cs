using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class AddQuestionEntryPage : ContentPage
{
    private readonly ViewModel.AddQuestionEntryViewModel _vm;

    public AddQuestionEntryPage(ViewModel.AddQuestionEntryViewModel vm)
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
            await _vm.LoadPaperAsync();
        });
    }
}