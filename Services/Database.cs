using Microsoft.Data.SqlClient;
using Online_Exam.Models;
using System.Data;
using static Online_Exam.Models.DeviceNetworkHelper;

namespace Online_Exam.Services;

public class Database
{
#if ANDROID
    private const string ServerAddress = "tcp:10.0.2.2,1433";
#else
    private const string ServerAddress = "localhost,1433";
#endif

    // Pooling=False prevents SqlClient from hanging Android's thread pool on socket cleanup
    private static readonly string _connectionString =
        $"Server={ServerAddress};Database=Online Exam System;User Id=Online_exam;Password=Sallu@31;" +
        "Encrypt=False;TrustServerCertificate=True;Connection Timeout=10;Command Timeout=10;Pooling=False;";

    // Prevents Android Emulator NAT router from choking on simultaneous TCP connections
    private static readonly SemaphoreSlim _dbLock = new(1, 1);

    private static Task<T> RunDbAsync<T>(Func<SqlConnection, Task<T>> work)
    {
        return Task.Factory.StartNew(async () =>
        {
            await _dbLock.WaitAsync().ConfigureAwait(false);
            try
            {
                using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync().ConfigureAwait(false);
                return await work(conn).ConfigureAwait(false);
            }
            finally
            {
                _dbLock.Release();
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();
    }

    private static Task RunDbAsync(Func<SqlConnection, Task> work) =>
        RunDbAsync(async conn => { await work(conn).ConfigureAwait(false); return true; });

    // ==================== UNIFIED USERS (1=ADMIN, 2=TEACHER, 3=STUDENT) ====================

    public Task<int> InsertUserAsync(string name, string cnic, string password, string confirmPassword, byte role, int? addedBy, int? teacherId = null, int? studentId = null) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Users_Insert", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@name", name);
        cmd.Parameters.AddWithValue("@cnic", cnic);
        cmd.Parameters.AddWithValue("@password", password);
        cmd.Parameters.AddWithValue("@confirm_password", confirmPassword);
        cmd.Parameters.AddWithValue("@role", role);
        cmd.Parameters.AddWithValue("@server_ip", DeviceNetworkHelper.GetLocalIpAddress());
        cmd.Parameters.AddWithValue("@added_by", (object?)addedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@teacher_id", (object?)teacherId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@student_id", (object?)studentId ?? DBNull.Value);

        var res = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
        return Convert.ToInt32(res);
    });

    public Task<UserModel?> LoginUnifiedUserAsync(string loginId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Users_Login", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@login_id", loginId);

        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        if (await reader.ReadAsync().ConfigureAwait(false))
        {
            return new UserModel
            {
                Id = reader.GetInt32(reader.GetOrdinal("id")),
                Name = reader.GetString(reader.GetOrdinal("name")),
                Cnic = reader.GetString(reader.GetOrdinal("cnic")),
                Password = reader.GetString(reader.GetOrdinal("password")),
                ConfirmPassword = reader.GetString(reader.GetOrdinal("confirm_password")),
                Role = reader.GetByte(reader.GetOrdinal("role")),
                ServerIp = reader.IsDBNull(reader.GetOrdinal("server_ip")) ? string.Empty : reader.GetString(reader.GetOrdinal("server_ip")),
                AddedBy = reader.IsDBNull(reader.GetOrdinal("added_by")) ? null : reader.GetInt32(reader.GetOrdinal("added_by")),
                AddedDate = reader.GetDateTime(reader.GetOrdinal("added_date")),
                StatusFlag = reader.GetByte(reader.GetOrdinal("status_flag")),
                TeacherId = reader.IsDBNull(reader.GetOrdinal("teacher_id")) ? null : reader.GetInt32(reader.GetOrdinal("teacher_id")),
                StudentId = reader.IsDBNull(reader.GetOrdinal("student_id")) ? null : reader.GetInt32(reader.GetOrdinal("student_id"))
            };
        }
        return null;
    });

    public Task<List<UserModel>> GetUsersByRoleAsync(byte? role = null) => RunDbAsync(async conn =>
    {
        var list = new List<UserModel>();
        using var cmd = new SqlCommand("usp_Users_GetByRole", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@role", (object?)role ?? DBNull.Value);
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        int sr = 1;
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new UserModel
            {
                SrNo = sr++,
                Id = reader.GetSafeInt32("id"),
                Name = reader.GetSafeString("Name"),
                Cnic = reader.GetSafeString("Cnic"),
                Password = reader.GetSafeString("Password"),
                Role = reader.GetSafeByte("Role", 4),
                ServerIp = reader.GetSafeString("Server_ip"),
                AddedDate = reader.GetSafeDateTime("added_date")
            });
        }
        return list;
    });

    public Task UpdateUserAsync(int id, string name, string cnic, string? password, string? confirmPassword, byte role) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Users_Update", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@name", name);
        cmd.Parameters.AddWithValue("@cnic", cnic);
        cmd.Parameters.AddWithValue("@password", (object?)password ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@confirm_password", (object?)confirmPassword ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@role", role);
        cmd.Parameters.AddWithValue("@server_ip", DeviceNetworkHelper.GetLocalIpAddress());
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task SoftDeleteUserAsync(int id) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Users_SoftDelete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    // --------------------- PROFILE LOOKUPS BY ID -------------------------

    public Task<TeacherModel?> GetTeacherByIdAsync(int teacherId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Teacher_GetById", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@teacher_id", teacherId);

        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        if (await reader.ReadAsync().ConfigureAwait(false))
        {
            return new TeacherModel
            {
                TeacherId = reader.GetInt32(reader.GetOrdinal("Teacher_id")),
                EmployeeNo = reader.GetString(reader.GetOrdinal("Employe_no")),
                Dept = reader.GetString(reader.GetOrdinal("Dept")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                Username = reader.GetString(reader.GetOrdinal("Username"))
            };
        }
        return null;
    });

    public Task<StudentModel?> GetStudentByIdAsync(int studentId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Student_GetById", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@student_id", studentId);

        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        if (await reader.ReadAsync().ConfigureAwait(false))
        {
            return new StudentModel
            {
                StudentId = reader.GetInt32(reader.GetOrdinal("Student_id")),
                RegNo = reader.IsDBNull(reader.GetOrdinal("Reg_no")) ? string.Empty : reader.GetString(reader.GetOrdinal("Reg_no")),
                Name = reader.GetString(reader.GetOrdinal("name")),
                SessionId = reader.GetInt32(reader.GetOrdinal("Session_id")),
                SessionName = reader.GetString(reader.GetOrdinal("Session_name")),
                DegreeId = reader.GetInt32(reader.GetOrdinal("Degree_id")),
                DegreeName = reader.GetString(reader.GetOrdinal("Degree_name")),
                SemesterId = reader.GetInt32(reader.GetOrdinal("Semester_id")),
                SemesterNo = reader.GetByte(reader.GetOrdinal("Semester_no"))
            };
        }
        return null;
    });

    // ==================== LOOKUPS (SESSION, EXAM, DEGREE, SEMESTER) ====================

    public Task<List<SessionModel>> GetAllSessionsAsync() => RunDbAsync(async conn =>
    {
        var list = new List<SessionModel>();
        using var cmd = new SqlCommand("usp_Session_GetAll", conn) { CommandType = CommandType.StoredProcedure };
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new SessionModel
            {
                SessionId = reader.GetInt32(reader.GetOrdinal("Session_id")),
                SessionName = reader.GetString(reader.GetOrdinal("Session_name"))
            });
        }
        return list;
    });

    public Task InsertSessionAsync(string sessionName) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Session_Insert", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@session_name", sessionName);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task UpdateSessionAsync(int sessionId, string sessionName) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Session_Update", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@session_id", sessionId);
        cmd.Parameters.AddWithValue("@session_name", sessionName);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task DeleteSessionAsync(int sessionId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Session_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@session_id", sessionId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task<List<ExamModel>> GetAllExamsAsync() => RunDbAsync(async conn =>
    {
        var list = new List<ExamModel>();
        using var cmd = new SqlCommand("usp_Exam_GetAll", conn) { CommandType = CommandType.StoredProcedure };
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        int sr = 1;
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new ExamModel
            {
                SrNo = sr++,
                ExamId = reader.GetSafeInt32("Exam_id"),
                ExamCode = reader.GetSafeString("Exam_code"),
                ExamName = reader.GetSafeString("Exam_name"),
                AddedDate = reader.GetSafeDateTime("added_date"),
                AddedByName = reader.GetSafeString("Added_by_name", "Admin")
            });
        }
        return list;
    });

    public Task InsertExamAsync(string examCode, string? examName, int? addedBy) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Exam_Insert", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@exam_code", examCode);
        cmd.Parameters.AddWithValue("@exam_name", (object?)examName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@added_by", (object?)addedBy ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task UpdateExamAsync(int examId, string examCode, string? examName) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Exam_Update", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@exam_id", examId);
        cmd.Parameters.AddWithValue("@exam_code", examCode);
        cmd.Parameters.AddWithValue("@exam_name", (object?)examName ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task DeleteExamAsync(int examId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Exam_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@exam_id", examId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task<List<DegreeModel>> GetAllDegreesAsync() => RunDbAsync(async conn =>
    {
        var list = new List<DegreeModel>();
        using var cmd = new SqlCommand("usp_Degree_GetAll", conn) { CommandType = CommandType.StoredProcedure };
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new DegreeModel
            {
                DegreeId = reader.GetInt32(reader.GetOrdinal("Degree_id")),
                DegreeName = reader.GetString(reader.GetOrdinal("Degree_name"))
            });
        }
        return list;
    });

    public Task InsertDegreeAsync(string degreeName) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Degree_Insert", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@degree_name", degreeName);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task UpdateDegreeAsync(int degreeId, string degreeName) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Degree_Update", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@degree_id", degreeId);
        cmd.Parameters.AddWithValue("@degree_name", degreeName);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task DeleteDegreeAsync(int degreeId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Degree_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@degree_id", degreeId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task<List<SemesterModel>> GetAllSemestersAsync() => RunDbAsync(async conn =>
    {
        var list = new List<SemesterModel>();
        using var cmd = new SqlCommand("usp_Semester_GetAll", conn) { CommandType = CommandType.StoredProcedure };
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new SemesterModel
            {
                SemesterId = reader.GetInt32(reader.GetOrdinal("Semester_id")),
                SemesterNo = reader.GetByte(reader.GetOrdinal("Semester_no")),
                YearNo = reader.IsDBNull(reader.GetOrdinal("Year_no")) ? null : reader.GetByte(reader.GetOrdinal("Year_no"))
            });
        }
        return list;
    });

    public Task InsertSemesterAsync(byte semesterNo, byte? yearNo) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Semester_Insert", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@semester_no", semesterNo);
        cmd.Parameters.AddWithValue("@year_no", (object?)yearNo ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task UpdateSemesterAsync(int semesterId, byte semesterNo, byte yearNo) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Semester_Update", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@semester_id", semesterId);
        cmd.Parameters.AddWithValue("@semester_no", semesterNo);
        cmd.Parameters.AddWithValue("@year_no", yearNo);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task DeleteSemesterAsync(int semesterId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Semester_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@semester_id", semesterId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    // ==================== SUBJECTS ====================

    public Task<List<SubjectModel>> GetSubjectsAsync(int? degreeId = null, int? semesterId = null) => RunDbAsync(async conn =>
    {
        var list = new List<SubjectModel>();
        using var cmd = new SqlCommand("usp_Subject_GetByDegreeSemester", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@degree_id", (object?)degreeId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@semester_id", (object?)semesterId ?? DBNull.Value);
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        int sr = 1;
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new SubjectModel
            {
                SrNo = sr++,
                SubjectId = reader.GetSafeInt32("Subject_id"),
                SubjectCode = reader.GetSafeString("Subject_code"),
                SubjectName = reader.GetSafeString("Subject_name"),
                DegreeId = reader.GetSafeInt32("Degree_id"),
                DegreeName = reader.GetSafeString("Degree_name"),
                SemesterId = reader.GetSafeInt32("Semester_id"),
                SemesterNo = reader.GetSafeByte("Semester_no"),
                AddedDate = reader.GetSafeDateTime("added_date"),
                AddedByName = reader.GetSafeString("Added_by_name", "Admin")
            });
        }
        return list;
    });

    public Task InsertSubjectAsync(string? subjectCode, string subjectName, int degreeId, int semesterId, int? addedBy) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Subject_Insert", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@subject_code", (object?)subjectCode ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@subject_name", subjectName);
        cmd.Parameters.AddWithValue("@degree_id", degreeId);
        cmd.Parameters.AddWithValue("@semester_id", semesterId);
        cmd.Parameters.AddWithValue("@added_by", (object?)addedBy ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task UpdateSubjectAsync(int subjectId, string? subjectCode, string subjectName, int degreeId, int semesterId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Subject_Update", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@subject_id", subjectId);
        cmd.Parameters.AddWithValue("@subject_code", (object?)subjectCode ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@subject_name", subjectName);
        cmd.Parameters.AddWithValue("@degree_id", degreeId);
        cmd.Parameters.AddWithValue("@semester_id", semesterId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task DeleteSubjectAsync(int subjectId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Subject_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@subject_id", subjectId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    // ==================== TEACHERS ====================

    public Task<List<TeacherModel>> GetAllTeachersAsync() => RunDbAsync(async conn =>
    {
        var list = new List<TeacherModel>();
        using var cmd = new SqlCommand("usp_Teacher_GetAll", conn) { CommandType = CommandType.StoredProcedure };
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new TeacherModel
            {
                TeacherId = reader.GetInt32(reader.GetOrdinal("Teacher_id")),
                EmployeeNo = reader.GetString(reader.GetOrdinal("Employe_no")),
                Dept = reader.GetString(reader.GetOrdinal("Dept")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                Username = reader.GetString(reader.GetOrdinal("Username"))
            });
        }
        return list;
    });

    public Task<int> InsertTeacherAsync(string empNo, string dept, string name, string username, string passwordHash) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Teacher_Insert", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@employee_no", empNo);
        cmd.Parameters.AddWithValue("@department", dept);
        cmd.Parameters.AddWithValue("@name", name);
        cmd.Parameters.AddWithValue("@username", username);
        cmd.Parameters.AddWithValue("@password_hash", passwordHash);
        var res = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
        return Convert.ToInt32(res);
    });

    public Task UpdateTeacherAsync(int teacherId, string empNo, string dept, string name, string username, string? passwordHash) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Teacher_Update", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@teacher_id", teacherId);
        cmd.Parameters.AddWithValue("@employee_no", empNo);
        cmd.Parameters.AddWithValue("@department", dept);
        cmd.Parameters.AddWithValue("@name", name);
        cmd.Parameters.AddWithValue("@username", username);
        cmd.Parameters.AddWithValue("@password_hash", (object?)passwordHash ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task DeleteTeacherAsync(int teacherId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Teacher_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@teacher_id", teacherId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    // ==================== STUDENTS & ASSIGNMENTS ====================

    public Task<List<StudentModel>> GetAllStudentsAsync() => RunDbAsync(async conn =>
    {
        var list = new List<StudentModel>();
        using var cmd = new SqlCommand("usp_Student_GetAll", conn) { CommandType = CommandType.StoredProcedure };
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new StudentModel
            {
                StudentId = reader.GetInt32(reader.GetOrdinal("Student_id")),
                RegNo = reader.IsDBNull(reader.GetOrdinal("Reg_no")) ? string.Empty : reader.GetString(reader.GetOrdinal("Reg_no")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                SessionId = reader.GetInt32(reader.GetOrdinal("Session_id")),
                SessionName = reader.GetString(reader.GetOrdinal("Session_name")),
                DegreeId = reader.GetInt32(reader.GetOrdinal("Degree_id")),
                DegreeName = reader.GetString(reader.GetOrdinal("Degree_name")),
                SemesterId = reader.GetInt32(reader.GetOrdinal("Semester_id")),
                SemesterNo = reader.GetByte(reader.GetOrdinal("Semester_no"))
            });
        }
        return list;
    });

    public Task<int> InsertStudentAsync(string? regNo, string name, int sessionId, int degreeId, int semesterId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Student_Insert", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@reg_no", (object?)regNo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@name", name);
        cmd.Parameters.AddWithValue("@session_id", sessionId);
        cmd.Parameters.AddWithValue("@degree_id", degreeId);
        cmd.Parameters.AddWithValue("@semester_id", semesterId);
        var res = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
        return Convert.ToInt32(res);
    });

    public Task UpdateStudentAsync(int studentId, string? regNo, string name, int sessionId, int degreeId, int semesterId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Student_Update", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@student_id", studentId);
        cmd.Parameters.AddWithValue("@reg_no", (object?)regNo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@name", name);
        cmd.Parameters.AddWithValue("@session_id", sessionId);
        cmd.Parameters.AddWithValue("@degree_id", degreeId);
        cmd.Parameters.AddWithValue("@semester_id", semesterId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task DeleteStudentAsync(int studentId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Student_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@student_id", studentId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task AssignStudentSubjectAsync(int studentId, int subjectId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_StudentSubject_Assign", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@student_id", studentId);
        cmd.Parameters.AddWithValue("@subject_id", subjectId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task AssignTeacherStudentAsync(int teacherId, int studentId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_TeacherStudent_Assign", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@teacher_id", teacherId);
        cmd.Parameters.AddWithValue("@student_id", studentId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    // ==================== IP ADDRESSES ====================

    public Task<List<IpAddressModel>> GetAllIpAddressesAsync() => RunDbAsync(async conn =>
    {
        var list = new List<IpAddressModel>();
        using var cmd = new SqlCommand("usp_IpAddress_GetAll", conn) { CommandType = CommandType.StoredProcedure };
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        int sr = 1;
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new IpAddressModel
            {
                SrNo = sr++,
                IpId = reader.GetSafeInt32("Ip_id"),
                IpAddress = reader.GetSafeString("Ip_address"),
                AddedDate = reader.GetSafeDateTime("added_date"),
                AddedByName = reader.GetSafeString("Added_by_name", "Admin")
            });
        }
        return list;
    });

    public Task InsertIpAddressAsync(string ipAddress, int? addedBy) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_IpAddress_Insert", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@ip_address", ipAddress);
        cmd.Parameters.AddWithValue("@added_by", (object?)addedBy ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task UpdateIpAddressAsync(int ipId, string ipAddress) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_IpAddress_Update", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@ip_id", ipId);
        cmd.Parameters.AddWithValue("@ip_address", ipAddress);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task DeleteIpAddressAsync(int ipId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_IpAddress_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@ip_id", ipId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    // ==================== TEACHER PAPERS, QUESTIONS & ASSIGNED STUDENTS ====================

    public Task<int> CreatePaperAsync(int sessionId, int examId, int degreeId, int semesterId, int subjectId, int createdBy) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Paper_Create", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@session_id", sessionId);
        cmd.Parameters.AddWithValue("@exam_id", examId);
        cmd.Parameters.AddWithValue("@degree_id", degreeId);
        cmd.Parameters.AddWithValue("@semester_id", semesterId);
        cmd.Parameters.AddWithValue("@subject_id", subjectId);
        cmd.Parameters.AddWithValue("@created_by", createdBy);

        var result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
        return Convert.ToInt32(result);
    });

    public Task<List<PaperModel>> GetPapersListAsync(int? sessionId = null, int? examId = null, int? degreeId = null, int? semesterId = null, int? subjectId = null, int? createdBy = null) => RunDbAsync(async conn =>
    {
        var list = new List<PaperModel>();
        using var cmd = new SqlCommand("usp_Paper_GetList", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@session_id", (object?)sessionId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@exam_id", (object?)examId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@degree_id", (object?)degreeId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@semester_id", (object?)semesterId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@subject_id", (object?)subjectId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@created_by", (object?)createdBy ?? DBNull.Value);

        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new PaperModel
            {
                PaperId = reader.GetInt32(reader.GetOrdinal("Paper_id")),
                SessionName = reader.GetString(reader.GetOrdinal("Session_name")),
                ExamCode = reader.GetString(reader.GetOrdinal("Exam_code")),
                DegreeName = reader.GetString(reader.GetOrdinal("Degree_name")),
                SemesterNo = reader.GetByte(reader.GetOrdinal("Semester_no")),
                SubjectName = reader.GetString(reader.GetOrdinal("Subject_name")),
                CreatedByName = reader.GetString(reader.GetOrdinal("Created_by_name")),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("Created_at")),
                QuestionCount = reader.GetInt32(reader.GetOrdinal("Question_count"))
            });
        }
        return list;
    });

    public Task DeletePaperAsync(int paperId, int? teacherId = null) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Paper_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@paper_id", paperId);
        cmd.Parameters.AddWithValue("@teacher_id", (object?)teacherId ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task InsertQuestionAsync(int paperId, string questionText, string optA, string optB, string optC, string optD, string correctOpt) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Question_Insert", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@paper_id", paperId);
        cmd.Parameters.AddWithValue("@question_text", questionText);
        cmd.Parameters.AddWithValue("@option_a", optA);
        cmd.Parameters.AddWithValue("@option_b", optB);
        cmd.Parameters.AddWithValue("@option_c", optC);
        cmd.Parameters.AddWithValue("@option_d", optD);
        cmd.Parameters.AddWithValue("@correct_option", correctOpt);
        await cmd.ExecuteScalarAsync().ConfigureAwait(false);
    });

    public Task UpdateQuestionAsync(int questionId, string questionText, string optA, string optB, string optC, string optD, string correctOpt) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Question_Update", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@question_id", questionId);
        cmd.Parameters.AddWithValue("@question_text", questionText);
        cmd.Parameters.AddWithValue("@option_a", optA);
        cmd.Parameters.AddWithValue("@option_b", optB);
        cmd.Parameters.AddWithValue("@option_c", optC);
        cmd.Parameters.AddWithValue("@option_d", optD);
        cmd.Parameters.AddWithValue("@correct_option", correctOpt);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task DeleteQuestionAsync(int questionId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_Question_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@question_id", questionId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task<List<QuestionModel>> GetQuestionsByPaperTeacherAsync(int paperId) => RunDbAsync(async conn =>
    {
        var list = new List<QuestionModel>();
        using var cmd = new SqlCommand("usp_Question_GetByPaper_Teacher", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@paper_id", paperId);

        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new QuestionModel
            {
                QuestionId = reader.GetInt32(reader.GetOrdinal("Question_id")),
                PaperId = paperId,
                QuestionText = reader.GetString(reader.GetOrdinal("Question_text")),
                OptionA = reader.GetString(reader.GetOrdinal("Option_a")),
                OptionB = reader.GetString(reader.GetOrdinal("Option_b")),
                OptionC = reader.GetString(reader.GetOrdinal("Option_c")),
                OptionD = reader.GetString(reader.GetOrdinal("Option_d")),
                CorrectOption = reader.GetString(reader.GetOrdinal("Correct_option"))
            });
        }
        return list;
    });

    public Task<List<StudentModel>> GetStudentsByTeacherAsync(int teacherId) => RunDbAsync(async conn =>
    {
        var list = new List<StudentModel>();
        using var cmd = new SqlCommand("usp_TeacherStudent_GetStudentsByTeacher", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@teacher_id", teacherId);

        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new StudentModel
            {
                StudentId = reader.GetInt32(reader.GetOrdinal("Student_id")),
                RegNo = reader.IsDBNull(reader.GetOrdinal("Reg_no")) ? string.Empty : reader.GetString(reader.GetOrdinal("Reg_no")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                DegreeName = reader.GetString(reader.GetOrdinal("Degree_name")),
                SemesterNo = reader.GetByte(reader.GetOrdinal("Semester_no"))
            });
        }
        return list;
    });

    // ==================== TEACHER PAPERS (ADD / LIST / QUESTIONS / TRY-RUN / LOCK / COPY / ATTENDANCE) ====================

    public Task<int> AddTeacherPaperAsync(int examId, int degreeId, int semesterId, int subjectId, int? groupId, int? teacherId, int? addedBy) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_Add", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@ExamId", examId);
            cmd.Parameters.AddWithValue("@DegreeId", degreeId);
            cmd.Parameters.AddWithValue("@SemesterId", semesterId);
            cmd.Parameters.AddWithValue("@SubjectId", subjectId);
            cmd.Parameters.AddWithValue("@GroupId", (object?)groupId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@TeacherId", (object?)teacherId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@AddedBy", (object?)addedBy ?? DBNull.Value);
            var result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
        });

    public Task<List<TeacherPaperItemModel>> GetTeacherPapersAsync(int? teacherId = null, bool onlyLocked = false, bool onlyAttendance = false) =>
        RunDbAsync(async conn =>
        {
            var list = new List<TeacherPaperItemModel>();
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_List", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@TeacherId", (object?)teacherId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@OnlyLocked", onlyLocked ? 1 : 0);
            cmd.Parameters.AddWithValue("@OnlyAttendance", onlyAttendance ? 1 : 0);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            int sr = 1;
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                int rawGroupId = reader.GetSafeInt32("Group_id");
                list.Add(new TeacherPaperItemModel
                {
                    SrNo = reader.HasColumn("SrNo") ? reader.GetSafeInt32("SrNo", sr) : sr,
                    PaperId = reader.GetSafeInt32("Paper_id"),
                    ExamId = reader.GetSafeInt32("Exam_id"),
                    ExamCode = reader.GetSafeString("ExamCode"),
                    DegreeId = reader.GetSafeInt32("Degree_id"),
                    DegreeName = reader.GetSafeString("DegreeName"),
                    SemesterId = reader.GetSafeInt32("Semester_id"),
                    SemesterNo = reader.GetSafeByte("SemesterNo"),
                    SubjectId = reader.GetSafeInt32("Subject_id"),
                    SubjectName = reader.GetSafeString("SubjectName"),
                    GroupId = rawGroupId > 0 ? rawGroupId : null,
                    GroupName = reader.GetSafeString("GroupName", "General"),
                    TryRunPassword = reader.GetSafeString("TryRunPassword"),
                    IsLocked = reader.HasColumn("IsLocked") && !reader.IsDBNull(reader.GetOrdinal("IsLocked")) && Convert.ToBoolean(reader["IsLocked"]),
                    AttendanceMarked = reader.HasColumn("AttendanceMarked") && !reader.IsDBNull(reader.GetOrdinal("AttendanceMarked")) && Convert.ToBoolean(reader["AttendanceMarked"]),
                    QuestionCount = reader.GetSafeInt32("QuestionCount")
                });
                sr++;
            }
            return list;
        });

    public Task AddPaperQuestionAsync(int paperId, int questionOrder, string questionText, string optionA, string optionB, string optionC, string optionD, string correctOption) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_AddQuestion", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@PaperId", paperId);
            cmd.Parameters.AddWithValue("@QuestionOrder", questionOrder);
            cmd.Parameters.AddWithValue("@QuestionText", questionText);
            cmd.Parameters.AddWithValue("@OptionA", optionA);
            cmd.Parameters.AddWithValue("@OptionB", optionB);
            cmd.Parameters.AddWithValue("@OptionC", optionC);
            cmd.Parameters.AddWithValue("@OptionD", optionD);
            cmd.Parameters.AddWithValue("@CorrectOption", correctOption);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<List<EditableQuestionModel>> GetPaperQuestionsForEditAsync(int paperId) =>
        RunDbAsync(async conn =>
        {
            var list = new List<EditableQuestionModel>();
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_GetQuestions", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@PaperId", paperId);
            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            int sr = 1;
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new EditableQuestionModel
                {
                    SrNo = reader.HasColumn("SrNo") ? reader.GetSafeInt32("SrNo", sr) : sr,
                    QuestionId = reader.GetSafeInt32("Question_id"),
                    PaperId = reader.GetSafeInt32("Paper_id"),
                    QuestionText = reader.GetSafeString("QuestionText"),
                    OptionA = reader.GetSafeString("OptionA"),
                    OptionB = reader.GetSafeString("OptionB"),
                    OptionC = reader.GetSafeString("OptionC"),
                    OptionD = reader.GetSafeString("OptionD"),
                    CorrectOption = reader.GetSafeString("CorrectOption", "A")
                });
                sr++;
            }
            return list;
        });

    public Task UpdatePaperQuestionAsync(int questionId, int paperId, string questionText, string optionA, string optionB, string optionC, string optionD, string correctOption) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_UpdateQuestion", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@QuestionId", questionId);
            cmd.Parameters.AddWithValue("@PaperId", paperId);
            cmd.Parameters.AddWithValue("@QuestionText", questionText);
            cmd.Parameters.AddWithValue("@OptionA", optionA);
            cmd.Parameters.AddWithValue("@OptionB", optionB);
            cmd.Parameters.AddWithValue("@OptionC", optionC);
            cmd.Parameters.AddWithValue("@OptionD", optionD);
            cmd.Parameters.AddWithValue("@CorrectOption", correctOption);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task SetTryRunPasswordAsync(int paperId, string tryRunPassword) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_SetTryRunPassword", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@PaperId", paperId);
            cmd.Parameters.AddWithValue("@TryRunPassword", tryRunPassword);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<List<EditableQuestionModel>> StartTryRunPaperAsync(int paperId, string tryRunPassword) =>
        RunDbAsync(async conn =>
        {
            var list = new List<EditableQuestionModel>();
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_StartTryRun", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@PaperId", paperId);
            cmd.Parameters.AddWithValue("@TryRunPassword", tryRunPassword);
            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            int sr = 1;
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new EditableQuestionModel
                {
                    SrNo = reader.HasColumn("SrNo") ? reader.GetSafeInt32("SrNo", sr) : sr,
                    QuestionId = reader.GetSafeInt32("Question_id"),
                    PaperId = reader.GetSafeInt32("Paper_id"),
                    QuestionText = reader.GetSafeString("QuestionText"),
                    OptionA = reader.GetSafeString("OptionA"),
                    OptionB = reader.GetSafeString("OptionB"),
                    OptionC = reader.GetSafeString("OptionC"),
                    OptionD = reader.GetSafeString("OptionD"),
                    CorrectOption = reader.GetSafeString("CorrectOption", "A")
                });
                sr++;
            }
            return list;
        });

    public Task LockTeacherPaperAsync(int paperId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_Lock", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@PaperId", paperId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<int> CopyTeacherPaperAsync(int sourcePaperId, int targetDegreeId, int targetSemId, int targetSubjId, int? targetGroupId, int? teacherId, int? addedBy) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_Copy", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@SourcePaperId", sourcePaperId);
            cmd.Parameters.AddWithValue("@TargetDegreeId", targetDegreeId);
            cmd.Parameters.AddWithValue("@TargetSemId", targetSemId);
            cmd.Parameters.AddWithValue("@TargetSubjId", targetSubjId);
            cmd.Parameters.AddWithValue("@TargetGroupId", (object?)targetGroupId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@TeacherId", (object?)teacherId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@AddedBy", (object?)addedBy ?? DBNull.Value);
            var result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
        });

    public Task MarkPaperAttendanceAsync(int paperId, int? markedBy) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_MarkAttendance", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@PaperId", paperId);
            cmd.Parameters.AddWithValue("@MarkedBy", (object?)markedBy ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    // ==================== STUDENT DASHBOARD & EXAM VIEW ====================

    public Task<List<StudentAvailablePaperModel>> GetAvailablePapersForStudentAsync(int studentId) => RunDbAsync(async conn =>
    {
        var list = new List<StudentAvailablePaperModel>();
        using var cmd = new SqlCommand("usp_Student_GetAvailablePapers", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@student_id", studentId);

        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new StudentAvailablePaperModel
            {
                PaperId = reader.GetInt32(reader.GetOrdinal("Paper_id")),
                ExamCode = reader.GetString(reader.GetOrdinal("Exam_code")),
                SubjectId = reader.GetInt32(reader.GetOrdinal("Subject_id")),
                SubjectName = reader.GetString(reader.GetOrdinal("Subject_name"))
            });
        }
        return list;
    });

    public Task<List<SubjectModel>> GetSubjectsByStudentAsync(int studentId) => RunDbAsync(async conn =>
    {
        var list = new List<SubjectModel>();
        using var cmd = new SqlCommand("usp_StudentSubject_GetByStudent", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@student_id", studentId);

        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new SubjectModel
            {
                SubjectId = reader.GetInt32(reader.GetOrdinal("Subject_id")),
                SubjectName = reader.GetString(reader.GetOrdinal("Subject_name"))
            });
        }
        return list;
    });

    public Task<List<TeacherModel>> GetTeachersByStudentAsync(int studentId) => RunDbAsync(async conn =>
    {
        var list = new List<TeacherModel>();
        using var cmd = new SqlCommand("usp_TeacherStudent_GetTeachersByStudent", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@student_id", studentId);

        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new TeacherModel
            {
                TeacherId = reader.GetInt32(reader.GetOrdinal("Teacher_id")),
                EmployeeNo = reader.GetString(reader.GetOrdinal("Employe_no")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                Dept = reader.GetString(reader.GetOrdinal("Dept"))
            });
        }
        return list;
    });

    public Task<List<StudentExamQuestionModel>> GetStudentPaperQuestionsAsync(
        int studentId, int sessionId, int examId, int degreeId, int semesterId, int subjectId) => RunDbAsync(async conn =>
        {
            var list = new List<StudentExamQuestionModel>();
            using var cmd = new SqlCommand("usp_Student_ViewPaper", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@student_id", studentId);
            cmd.Parameters.AddWithValue("@session_id", sessionId);
            cmd.Parameters.AddWithValue("@exam_id", examId);
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            cmd.Parameters.AddWithValue("@subject_id", subjectId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            int qNo = 1;
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new StudentExamQuestionModel
                {
                    QuestionId = reader.GetInt32(reader.GetOrdinal("Question_id")),
                    QuestionNumber = qNo++,
                    QuestionText = reader.GetString(reader.GetOrdinal("Question_text")),
                    OptionA = reader.GetString(reader.GetOrdinal("Option_a")),
                    OptionB = reader.GetString(reader.GetOrdinal("Option_b")),
                    OptionC = reader.GetString(reader.GetOrdinal("Option_c")),
                    OptionD = reader.GetString(reader.GetOrdinal("Option_d"))
                });
            }
            return list;
        });

    // ==================== GROUPS ====================

    public Task<List<SubjectGroupModel>> GetAllSubjectGroupsAsync() => RunDbAsync(async conn =>
    {
        var list = new List<SubjectGroupModel>();
        using var cmd = new SqlCommand("usp_SubjectGroup_GetAll", conn) { CommandType = CommandType.StoredProcedure };
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new SubjectGroupModel
            {
                GroupId = reader.GetInt32(reader.GetOrdinal("Group_id")),
                GroupName = reader.GetString(reader.GetOrdinal("Group_name"))
            });
        }
        return list;
    });

    // ==================== 1. SUBJECT ALLOCATION ====================

    public Task InsertSubjectAllocationAsync(
        int examId, int degreeId, int semesterId, int subjectId,
        int groupId, int teacherId, DateTime paperDate, TimeSpan startTime, int? addedBy) => RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("usp_SubjectAllocation_Insert", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@exam_id", examId);
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            cmd.Parameters.AddWithValue("@subject_id", subjectId);
            cmd.Parameters.AddWithValue("@group_id", groupId);
            cmd.Parameters.AddWithValue("@teacher_id", teacherId);
            cmd.Parameters.AddWithValue("@paper_date", paperDate.Date);
            cmd.Parameters.AddWithValue("@paper_start_time", startTime);
            cmd.Parameters.AddWithValue("@added_by", (object?)addedBy ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<List<SubjectAllocationModel>> SearchSubjectAllocationsAsync(int? examId = null, int? subjectId = null) => RunDbAsync(async conn =>
    {
        var list = new List<SubjectAllocationModel>();
        using var cmd = new SqlCommand("usp_SubjectAllocation_Search", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@exam_id", (object?)examId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@subject_id", (object?)subjectId ?? DBNull.Value);
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        int sr = 1;
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new SubjectAllocationModel
            {
                SrNo = sr++,
                AllocationId = reader.GetInt32(reader.GetOrdinal("Allocation_id")),
                ExamCode = reader.GetString(reader.GetOrdinal("Exam_code")),
                DegreeName = reader.GetString(reader.GetOrdinal("Degree_name")),
                SemesterNo = reader.GetByte(reader.GetOrdinal("Semester_no")),
                SubjectName = reader.GetString(reader.GetOrdinal("Subject_name")),
                GroupName = reader.GetString(reader.GetOrdinal("Group_name")),
                TeacherName = reader.GetString(reader.GetOrdinal("Teacher_name")),
                PaperDate = reader.GetDateTime(reader.GetOrdinal("Paper_date")),
                PaperStartTime = (TimeSpan)reader["Paper_start_time"],
                TotalQuestion = reader.GetInt32(reader.GetOrdinal("Total_question")),
                AttemptedQuestion = reader.GetInt32(reader.GetOrdinal("Attempted_question")),
                PpStatus = reader.GetString(reader.GetOrdinal("Pp_status")),
                IsLocked = reader.GetBoolean(reader.GetOrdinal("Is_locked"))
            });
        }
        return list;
    });

    public Task ToggleSubjectAllocationLockAsync(int allocationId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_SubjectAllocation_ToggleLock", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@allocation_id", allocationId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    public Task DeleteSubjectAllocationAsync(int allocationId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_SubjectAllocation_Delete", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@allocation_id", allocationId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    // ==================== 2. COMPILE RESULT ====================

    public Task<List<CompiledResultModel>> CompileResultsAsync(
        int examId, int degreeId, int semesterId, int subjectId, int groupId, string resultType, int? compiledBy) => RunDbAsync(async conn =>
        {
            var list = new List<CompiledResultModel>();
            using var cmd = new SqlCommand("usp_CompileResult_Process", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@exam_id", examId);
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            cmd.Parameters.AddWithValue("@subject_id", subjectId);
            cmd.Parameters.AddWithValue("@group_id", groupId);
            cmd.Parameters.AddWithValue("@result_type", resultType);
            cmd.Parameters.AddWithValue("@compiled_by", (object?)compiledBy ?? DBNull.Value);
            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            int sr = 1;
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new CompiledResultModel
                {
                    SrNo = sr++,
                    ResultId = reader.GetInt32(reader.GetOrdinal("Result_id")),
                    RegNo = reader.IsDBNull(reader.GetOrdinal("Reg_no")) ? "" : reader.GetString(reader.GetOrdinal("Reg_no")),
                    StudentName = reader.GetString(reader.GetOrdinal("Student_name")),
                    ExamCode = reader.GetString(reader.GetOrdinal("Exam_code")),
                    DegreeName = reader.GetString(reader.GetOrdinal("Degree_name")),
                    SemesterNo = reader.GetByte(reader.GetOrdinal("Semester_no")),
                    SubjectName = reader.GetString(reader.GetOrdinal("Subject_name")),
                    GroupName = reader.GetString(reader.GetOrdinal("Group_name")),
                    TotalMarks = reader.GetInt32(reader.GetOrdinal("Total_marks")),
                    ObtainedMarks = reader.GetInt32(reader.GetOrdinal("Obtained_marks")),
                    CorrectAnswers = reader.GetInt32(reader.GetOrdinal("Correct_answers")),
                    ResultType = reader.GetString(reader.GetOrdinal("Result_type"))
                });
            }
            return list;
        });

    // ==================== 3. PAPER DETAIL ====================

    public Task<List<PaperDetailModel>> FilterPaperDetailsAsync(
        int? examId = null, int? degreeId = null, int? semesterId = null, int? subjectId = null, int? groupId = null) => RunDbAsync(async conn =>
        {
            var list = new List<PaperDetailModel>();
            using var cmd = new SqlCommand("usp_PaperDetail_Filter", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@exam_id", (object?)examId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@degree_id", (object?)degreeId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@semester_id", (object?)semesterId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@subject_id", (object?)subjectId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@group_id", (object?)groupId ?? DBNull.Value);
            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            int sr = 1;
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new PaperDetailModel
                {
                    SrNo = sr++,
                    PaperId = reader.GetInt32(reader.GetOrdinal("Paper_id")),
                    ExamCode = reader.GetString(reader.GetOrdinal("Exam_code")),
                    DegreeName = reader.GetString(reader.GetOrdinal("Degree_name")),
                    SemesterNo = reader.GetByte(reader.GetOrdinal("Semester_no")),
                    SubjectName = reader.GetString(reader.GetOrdinal("Subject_name")),
                    GroupName = reader.GetString(reader.GetOrdinal("Group_name")),
                    TeacherName = reader.GetString(reader.GetOrdinal("Teacher_name")),
                    TotalQuestions = reader.GetInt32(reader.GetOrdinal("Total_questions"))
                });
            }
            return list;
        });

    public Task AddPaperDetailAsync(int examId, int degreeId, int semesterId, int subjectId, int groupId) => RunDbAsync(async conn =>
    {
        using var cmd = new SqlCommand("usp_PaperDetail_Add", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@exam_id", examId);
        cmd.Parameters.AddWithValue("@degree_id", degreeId);
        cmd.Parameters.AddWithValue("@semester_id", semesterId);
        cmd.Parameters.AddWithValue("@subject_id", subjectId);
        cmd.Parameters.AddWithValue("@group_id", groupId);
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    });

    // ==================== 4. USERS MONITORING TABS ====================

    public Task<List<UserMonitoringModel>> GetUsersMonitoringAsync(bool onlyCurrent) => RunDbAsync(async conn =>
    {
        var list = new List<UserMonitoringModel>();
        using var cmd = new SqlCommand("usp_UsersMonitoring_Get", conn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@only_current", onlyCurrent ? 1 : 0);
        using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
        int sr = 1;
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            list.Add(new UserMonitoringModel
            {
                SrNo = sr++,
                LiveId = reader.GetInt32(reader.GetOrdinal("Live_id")),
                DegreeName = reader.GetString(reader.GetOrdinal("Degree_name")),
                SemesterNo = reader.GetByte(reader.GetOrdinal("Semester_no")),
                SubjectName = reader.GetString(reader.GetOrdinal("Subject_name")),
                StudentId = reader.GetInt32(reader.GetOrdinal("Student_id")),
                RegNo = reader.IsDBNull(reader.GetOrdinal("Reg_no")) ? "" : reader.GetString(reader.GetOrdinal("Reg_no")),
                StudentName = reader.GetString(reader.GetOrdinal("Student_name")),
                CorrectAnswer = reader.GetInt32(reader.GetOrdinal("Correct_answer"))
            });
        }
        return list;
    });

    internal async Task UpdateSubjectAsync(int value, string v, int degreeId, int semesterId)
    {
        throw new NotImplementedException();
    }

    internal async Task InsertSubjectAsync(string v, int degreeId, int semesterId)
    {
        throw new NotImplementedException();
    }

    internal async Task InsertUnifiedUserAsync(string name, string cnicVal, string passVal, byte roleVal, string v, int? id, object value1, object value2, object value3, object value4, object value5, object value6)
    {
        throw new NotImplementedException();
    }

    internal async Task UpdateUnifiedUserAsync(int value, string v1, string v2, string v3, byte role, string v4)
    {
        throw new NotImplementedException();
    }

    internal async Task<IEnumerable<object>> GetSubjectGroupsAsync()
    {
        throw new NotImplementedException();
    }
}

// Extension methods MUST live in a top-level, non-generic static class
// (not nested inside Database), otherwise you get error CS1109.
internal static class SqlReaderExtensions
{
    public static bool HasColumn(this SqlDataReader reader, string columnName)
    {
        for (int i = 0; i < reader.FieldCount; i++)
        {
            if (reader.GetName(i).Equals(columnName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static string GetSafeString(this SqlDataReader reader, string columnName, string fallback = "")
    {
        if (!reader.HasColumn(columnName)) return fallback;
        int ord = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ord) ? fallback : reader.GetString(ord);
    }

    public static DateTime GetSafeDateTime(this SqlDataReader reader, string columnName)
    {
        if (!reader.HasColumn(columnName)) return DateTime.Now;
        int ord = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ord) ? DateTime.Now : reader.GetDateTime(ord);
    }

    public static int GetSafeInt32(this SqlDataReader reader, string columnName, int fallback = 0)
    {
        if (!reader.HasColumn(columnName)) return fallback;
        int ord = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ord) ? fallback : reader.GetInt32(ord);
    }

    public static byte GetSafeByte(this SqlDataReader reader, string columnName, byte fallback = 0)
    {
        if (!reader.HasColumn(columnName)) return fallback;
        int ord = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ord) ? fallback : reader.GetByte(ord);
    }
}