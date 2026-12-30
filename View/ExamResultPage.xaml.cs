using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class ExamResultPage : ContentPage
{
    public ExamResultPage(ExamResultViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}