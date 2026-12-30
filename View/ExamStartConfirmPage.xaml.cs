using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class ExamStartConfirmPage : ContentPage
{
    private readonly ExamStartConfirmViewModel _vm;

    public ExamStartConfirmPage(ExamStartConfirmViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _vm.StartGateTimer(Dispatcher);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _vm.StopGateTimer();
    }
}