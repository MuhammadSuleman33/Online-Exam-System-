using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Online_Exam.Services;
using Online_Exam.View;
using Online_Exam.ViewModel;

namespace Online_Exam;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        // Services
        builder.Services.AddSingleton<Database>();

        // Auth & Dashboard
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<DynamicDashboardViewModel>();
        builder.Services.AddTransient<DynamicDashboardPage>();

        // Admin ViewModels & Views
        builder.Services.AddTransient<AddUserViewModel>();
        builder.Services.AddTransient<AddUserPage>();
        builder.Services.AddTransient<ExamCodeViewModel>();
        builder.Services.AddTransient<ExamCodePage>();
        builder.Services.AddTransient<IpAddressViewModel>();
        builder.Services.AddTransient<IpAddressPage>();
        builder.Services.AddTransient<SubjectViewModel>();
        builder.Services.AddTransient<ManageSubjectsPage>();
        builder.Services.AddTransient<SubjectAllocationViewModel>();
        builder.Services.AddTransient<SubjectAllocationPage>();
        builder.Services.AddTransient<CompileResultViewModel>();
        builder.Services.AddTransient<CompileResultPage>();
        builder.Services.AddTransient<PaperDetailViewModel>();
        builder.Services.AddTransient<PaperDetailPage>();
        builder.Services.AddTransient<UsersMonitoringViewModel>();
        builder.Services.AddTransient<UsersMonitoringPage>();

        // Teacher Examination Portal ViewModels & Views
        builder.Services.AddTransient<TeacherExaminationViewModel>();
        builder.Services.AddTransient<ViewQuestionPaperViewModel>();
        builder.Services.AddTransient<ViewModel.AddQuestionEntryViewModel>();

        builder.Services.AddTransient<AddQuestionPaperPage>();
        builder.Services.AddTransient<UploadQuestionPaperPage>();
        builder.Services.AddTransient<ViewAddedQuestionPapersPage>();
        builder.Services.AddTransient<ViewQuestionPaperPage>();
        builder.Services.AddTransient<SetTryRunPasswordPage>();
        builder.Services.AddTransient<TryRunPaperPage>();
        builder.Services.AddTransient<LockPaperPage>();
        builder.Services.AddTransient<CopyPaperPage>();
        builder.Services.AddTransient<AddStudentAttendancePage>();
        builder.Services.AddTransient<TryRunSessionPage>();
        builder.Services.AddTransient<AddQuestionEntryPage>();

        builder.Services.AddTransient<TryRunSessionViewModel>();

        builder.Services.AddTransient<ExamSelectionViewModel>();
        builder.Services.AddTransient<ExamSelectionPage>();
        builder.Services.AddTransient<ExamStartConfirmViewModel>();
        builder.Services.AddTransient<ExamStartConfirmPage>();
        builder.Services.AddTransient<ExamSessionViewModel>();
        builder.Services.AddTransient<ExamSessionPage>();
        builder.Services.AddTransient<ExamResultViewModel>();
        builder.Services.AddTransient<ExamResultPage>();

        return builder.Build();
    }
}