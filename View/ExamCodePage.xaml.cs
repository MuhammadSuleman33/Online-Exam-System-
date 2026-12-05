using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class ExamCodePage : ContentPage
{
    private readonly ExamCodeViewModel _vm;

    public ExamCodePage(ExamCodeViewModel vm)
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
            await _vm.LoadExamsAsync();
        });
    }
}