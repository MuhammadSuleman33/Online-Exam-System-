using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class ViewQuestionPaperPage : ContentPage
{
    private readonly ViewQuestionPaperViewModel _vm;

    public ViewQuestionPaperPage(ViewQuestionPaperViewModel vm)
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
            await _vm.LoadQuestionsAsync();
        });
    }
}