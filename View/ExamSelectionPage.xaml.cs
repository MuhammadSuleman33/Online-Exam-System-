using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class ExamSelectionPage : ContentPage
{
    private readonly ExamSelectionViewModel _vm;

    public ExamSelectionPage(ExamSelectionViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadAsync();
    }
}