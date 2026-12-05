using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class LockPaperPage : ContentPage
{
    private readonly TeacherExaminationViewModel _vm;

    public LockPaperPage(TeacherExaminationViewModel vm)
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