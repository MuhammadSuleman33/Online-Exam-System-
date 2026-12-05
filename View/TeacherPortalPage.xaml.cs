using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class TeacherPortalPage : ContentPage
{
    private readonly TeacherPortalViewModel _vm;

    public TeacherPortalPage(TeacherPortalViewModel vm)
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
            await _vm.LoadPortalAsync();
        });
    }
}