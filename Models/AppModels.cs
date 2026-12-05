using System.Net;
using System.Net.Sockets;

namespace Online_Exam.Models;

public static class UserSession
    {
        public static UserModel? CurrentUser { get; set; }
        public static TeacherModel? CurrentTeacher { get; set; }
        public static StudentModel? CurrentStudent { get; set; }
        public static PaperModel? SelectedPaper { get; set; }
        public static StudentAvailablePaperModel? SelectedAvailablePaper { get; set; }
        public static TeacherPaperItemModel? SelectedTeacherPaper { get; set; }
        public static TeacherPaperItemModel? SelectedTryRunPaper { get; set; }
    }


// 1. Users & Authentication
public class AdminModel
{
    public int AdminId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
}

public class TeacherModel
{
    public int TeacherId { get; set; }
    public string EmployeeNo { get; set; } = string.Empty;
    public string Dept { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
}


public class TeacherPaperItemModel
{
    public int SrNo { get; set; }
    public int PaperId { get; set; }
    public int ExamId { get; set; }
    public string ExamCode { get; set; } = string.Empty;
    public int DegreeId { get; set; }
    public string DegreeName { get; set; } = string.Empty;
    public int SemesterId { get; set; }
    public byte SemesterNo { get; set; }
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int? GroupId { get; set; }
    public string GroupName { get; set; } = "General";
    public string TryRunPassword { get; set; } = string.Empty;
    public bool IsLocked { get; set; }
    public bool AttendanceMarked { get; set; }
    public int QuestionCount { get; set; }
    public string LockStatusText => IsLocked ? "Locked" : "Unlocked";
}


public class StudentModel
{
    public int StudentId { get; set; }
    public string RegNo { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int SessionId { get; set; }
    public string SessionName { get; set; } = string.Empty;
    public int DegreeId { get; set; }
    public string DegreeName { get; set; } = string.Empty;
    public int SemesterId { get; set; }
    public byte SemesterNo { get; set; }
}

// 2. Lookup Entities
public class SessionModel
{
    public int SessionId { get; set; }
    public string SessionName { get; set; } = string.Empty;
}

public class ExamModel
{
    public int SrNo { get; set; }
    public int ExamId { get; set; }
    public string ExamCode { get; set; } = string.Empty;
    public string? ExamName { get; set; }
    public DateTime AddedDate { get; set; }
    public string AddedByName { get; set; } = string.Empty;
}

public class DegreeModel
{
    public int DegreeId { get; set; }
    public string DegreeName { get; set; } = string.Empty;
}

public class SemesterModel
{
    public int SemesterId { get; set; }
    public byte SemesterNo { get; set; }
    public byte? YearNo { get; set; }
}

public class SubjectModel
{
    public int SrNo { get; set; }
    public int SubjectId { get; set; }
    public string SubjectCode { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public int DegreeId { get; set; }
    public string DegreeName { get; set; } = string.Empty;
    public int SemesterId { get; set; }
    public byte SemesterNo { get; set; }
    public DateTime AddedDate { get; set; }
    public string AddedByName { get; set; } = string.Empty;
}
// 3. Papers & Questions
public class PaperModel
{
    public int PaperId { get; set; }
    public string SessionName { get; set; } = string.Empty;
    public string ExamCode { get; set; } = string.Empty;
    public string DegreeName { get; set; } = string.Empty;
    public byte SemesterNo { get; set; }
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public int QuestionCount { get; set; }
}

public class QuestionModel
{
    public int QuestionId { get; set; }
    public int PaperId { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public string OptionA { get; set; } = string.Empty;
    public string OptionB { get; set; } = string.Empty;
    public string OptionC { get; set; } = string.Empty;
    public string OptionD { get; set; } = string.Empty;
    public string? CorrectOption { get; set; } // Null when viewed by a Student
    public string? SelectedOption { get; set; } // Used in UI when student attempts exam
}

public class EditableQuestionModel
{
    public int SrNo { get; set; }
    public int QuestionId { get; set; }
    public int PaperId { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public string OptionA { get; set; } = string.Empty;
    public string OptionB { get; set; } = string.Empty;
    public string OptionC { get; set; } = string.Empty;
    public string OptionD { get; set; } = string.Empty;
    public string CorrectOption { get; set; } = "A";
}

public class StudentAvailablePaperModel
{
    public int PaperId { get; set; }
    public string ExamCode { get; set; } = string.Empty;
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
}

public class StudentExamQuestionModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public int QuestionId { get; set; }
    public int QuestionNumber { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public string OptionA { get; set; } = string.Empty;
    public string OptionB { get; set; } = string.Empty;
    public string OptionC { get; set; } = string.Empty;
    public string OptionD { get; set; } = string.Empty;

    private string? _selectedOption;
    public string? SelectedOption
    {
        get => _selectedOption;
        set
        {
            if (SetProperty(ref _selectedOption, value))
            {
                OnPropertyChanged(nameof(IsASelected));
                OnPropertyChanged(nameof(IsBSelected));
                OnPropertyChanged(nameof(IsCSelected));
                OnPropertyChanged(nameof(IsDSelected));
            }
        }
    }

    public bool IsASelected => SelectedOption == "A";
    public bool IsBSelected => SelectedOption == "B";
    public bool IsCSelected => SelectedOption == "C";
    public bool IsDSelected => SelectedOption == "D";
}


public class UserModel
{
    public int SrNo { get; set; }
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Cnic { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
    public byte Role { get; set; } // 1 = Admin, 2 = Teacher, 3 = Student, 4 = User
    public string ServerIp { get; set; } = string.Empty;
    public int? AddedBy { get; set; }
    public DateTime AddedDate { get; set; }
    public byte StatusFlag { get; set; } = 1;
    public int? TeacherId { get; set; }
    public int? StudentId { get; set; }

    public string RoleName => Role switch
    {
        1 => "Admin",
        2 => "Teacher",
        3 => "Student",
        _ => "User"
    };
}

public class IpAddressModel
{
    public int SrNo { get; set; }
    public int IpId { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    public DateTime AddedDate { get; set; }
    public string AddedByName { get; set; } = string.Empty;
}

public static class DeviceNetworkHelper
{
    public static string GetLocalIpAddress()
    {
        try
        {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            var ip = host.AddressList.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
            return ip?.ToString() ?? "10.0.2.2";
        }
        catch
        {
            return "10.0.2.2";
        }
    }

}

public class SubjectGroupModel
{
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    }


    public class SubjectAllocationModel
    {
        public int SrNo { get; set; }
        public int AllocationId { get; set; }
        public string ExamCode { get; set; } = string.Empty;
        public string DegreeName { get; set; } = string.Empty;
        public byte SemesterNo { get; set; }
        public string SubjectName { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public string TeacherName { get; set; } = string.Empty;
        public DateTime PaperDate { get; set; }
        public TimeSpan PaperStartTime { get; set; }
        public int TotalQuestion { get; set; }
        public int AttemptedQuestion { get; set; }
        public string PpStatus { get; set; } = string.Empty;
        public bool IsLocked { get; set; }
        public string LockText => IsLocked ? "Locked" : "Unlocked";
        public string StatusText => "Active";
    }

    public class CompiledResultModel
    {
        public int SrNo { get; set; }
        public int ResultId { get; set; }
        public string RegNo { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string ExamCode { get; set; } = string.Empty;
        public string DegreeName { get; set; } = string.Empty;
        public byte SemesterNo { get; set; }
        public string SubjectName { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public int TotalMarks { get; set; }
        public int ObtainedMarks { get; set; }
        public int CorrectAnswers { get; set; }
        public string ResultType { get; set; } = string.Empty;
    }

    public class PaperDetailModel
    {
        public int SrNo { get; set; }
        public int PaperId { get; set; }
        public string ExamCode { get; set; } = string.Empty;
        public string DegreeName { get; set; } = string.Empty;
        public byte SemesterNo { get; set; }
        public string SubjectName { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public string TeacherName { get; set; } = string.Empty;
        public int TotalQuestions { get; set; }
    }

    public class UserMonitoringModel
    {
        public int SrNo { get; set; }
        public int LiveId { get; set; }
        public string DegreeName { get; set; } = string.Empty;
        public byte SemesterNo { get; set; }
        public string SubjectName { get; set; } = string.Empty;
        public int StudentId { get; set; }
        public string RegNo { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public int CorrectAnswer { get; set; }
    }

