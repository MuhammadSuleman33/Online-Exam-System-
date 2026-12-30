using Online_Exam.View;

namespace Online_Exam;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Admin Routes
        Routing.RegisterRoute(nameof(AddUserPage), typeof(AddUserPage));
        Routing.RegisterRoute(nameof(ExamCodePage), typeof(ExamCodePage));
        Routing.RegisterRoute(nameof(IpAddressPage), typeof(IpAddressPage));
        Routing.RegisterRoute(nameof(ManageSubjectsPage), typeof(ManageSubjectsPage));
        Routing.RegisterRoute(nameof(SubjectAllocationPage), typeof(SubjectAllocationPage));
        Routing.RegisterRoute(nameof(CompileResultPage), typeof(CompileResultPage));
        Routing.RegisterRoute(nameof(PaperDetailPage), typeof(PaperDetailPage));
        Routing.RegisterRoute(nameof(UsersMonitoringPage), typeof(UsersMonitoringPage));

        // Teacher Examination Portal Routes
        Routing.RegisterRoute(nameof(AddQuestionPaperPage), typeof(AddQuestionPaperPage));
        Routing.RegisterRoute(nameof(UploadQuestionPaperPage), typeof(UploadQuestionPaperPage));
        Routing.RegisterRoute(nameof(ViewAddedQuestionPapersPage), typeof(ViewAddedQuestionPapersPage));
        Routing.RegisterRoute(nameof(ViewQuestionPaperPage), typeof(ViewQuestionPaperPage));
        Routing.RegisterRoute(nameof(SetTryRunPasswordPage), typeof(SetTryRunPasswordPage));
        Routing.RegisterRoute(nameof(TryRunPaperPage), typeof(TryRunPaperPage));
        Routing.RegisterRoute(nameof(LockPaperPage), typeof(LockPaperPage));
        Routing.RegisterRoute(nameof(CopyPaperPage), typeof(CopyPaperPage));
        Routing.RegisterRoute(nameof(AddStudentAttendancePage), typeof(AddStudentAttendancePage));
        Routing.RegisterRoute(nameof(TryRunSessionPage), typeof(TryRunSessionPage));
        Routing.RegisterRoute(nameof(AddQuestionEntryPage), typeof(AddQuestionEntryPage));

        Routing.RegisterRoute(nameof(ExamSelectionPage), typeof(ExamSelectionPage));
        Routing.RegisterRoute(nameof(ExamStartConfirmPage), typeof(ExamStartConfirmPage));
        Routing.RegisterRoute(nameof(ExamSessionPage), typeof(ExamSessionPage));
        Routing.RegisterRoute(nameof(ExamResultPage), typeof(ExamResultPage));


    }
}