using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class ExamSessionPage : ContentPage
{
    private readonly ExamSessionViewModel _vm;

    public ExamSessionPage(ExamSessionViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.InitializeAsync(Dispatcher);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _vm.StopTimers();
    }
}