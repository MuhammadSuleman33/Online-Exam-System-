using System.Data;
using Microsoft.Data.SqlClient;
using Online_Exam.Models;

namespace Online_Exam.Services;

public partial class Database : DatabaseBase
{
#if ANDROID
    private const string ServerAddress = "tcp:10.0.2.2,1433";
#else
    private const string ServerAddress = "localhost,1433";
#endif

    // Pooling=False prevents SqlClient from hanging Android's thread pool on socket cleanup
    private static readonly string _connectionString =
    "Server=tcp:db90535.public.databaseasp.net,1433;Database=db90535;" +
    "User Id=db90535;Password=jM?6K5m=3-Dz;" +
    "Encrypt=True;TrustServerCertificate=True;Connection Timeout=30;";

    // Prevents Android Emulator NAT router from choking on simultaneous TCP connections
    private static readonly SemaphoreSlim _dbLock = new(1, 1);

    internal static class ExamQuotaHelper
    {
        internal static int GetRequiredMcqCount(int creditHours)
        {
            return creditHours switch
            {
                <= 1 => 25,
                2 => 35,
                3 => 50,
                _ => 50
            };
        }
    }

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

    private static int ToInt32Safe(object? value, int fallback = 0)
    {
        if (value == null || value == DBNull.Value) return fallback;
        return Convert.ToInt32(value);
    }

    // =========================================================================
    // 1. ADMIN METHODS
    // =========================================================================

    // -------------------- UNIFIED USERS (1=ADMIN, 2=TEACHER, 3=STUDENT) --------

    public Task<int> InsertUserAsync(string name, string cnic, string password, string confirmPassword, byte role, int? addedBy, int? teacherId = null, int? studentId = null) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Users_Insert", conn) { CommandType = CommandType.StoredProcedure };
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
            return ToInt32Safe(res);
        });

    public Task<UserModel?> LoginUnifiedUserAsync(string loginId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Users_Login", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@login_id", loginId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            if (await reader.ReadAsync().ConfigureAwait(false))
            {
                int addedByRaw = reader.GetSafeInt32("added_by", -1);
                int teacherIdRaw = reader.GetSafeInt32("teacher_id", -1);
                int studentIdRaw = reader.GetSafeInt32("student_id", -1);

                return new UserModel
                {
                    Id = reader.GetSafeInt32("id"),
                    Name = reader.GetSafeString("name"),
                    Cnic = reader.GetSafeString("cnic"),
                    Password = reader.GetSafeString("password"),
                    ConfirmPassword = reader.GetSafeString("confirm_password"),
                    Role = reader.GetSafeByte("role", 4),
                    ServerIp = reader.GetSafeString("server_ip"),
                    AddedBy = addedByRaw > 0 ? addedByRaw : null,
                    AddedDate = reader.GetSafeDateTime("added_date"),
                    StatusFlag = reader.GetSafeByte("status_flag", 1),
                    TeacherId = teacherIdRaw > 0 ? teacherIdRaw : null,
                    StudentId = studentIdRaw > 0 ? studentIdRaw : null
                };
            }
            return null;
        });

    public Task<List<UserModel>> GetUsersByRoleAsync(byte? role = null) =>
        RunDbAsync(async conn =>
        {
            var list = new List<UserModel>();
            using var cmd = new SqlCommand("dbo.usp_Users_GetByRole", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@role", (object?)role ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            int sr = 1;
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                string empCode = reader.HasColumn("ua_emp_code")
                    ? reader.GetSafeString("ua_emp_code")
                    : reader.HasColumn("EmployeeNo")
                        ? reader.GetSafeString("EmployeeNo")
                        : string.Empty;

                string dept = reader.HasColumn("ua_dept")
                    ? reader.GetSafeString("ua_dept")
                    : reader.HasColumn("Department")
                        ? reader.GetSafeString("Department")
                        : string.Empty;

                list.Add(new UserModel
                {
                    SrNo = sr++,
                    Id = reader.GetSafeInt32("id"),
                    Name = reader.GetSafeString("Name"),
                    Cnic = reader.GetSafeString("Cnic"),
                    Password = reader.GetSafeString("Password"),
                    Role = reader.GetSafeByte("Role", 4),
                    ServerIp = reader.GetSafeString("Server_ip"),
                    AddedDate = reader.GetSafeDateTime("added_date"),
                    EmployeeNo = empCode,
                    Department = dept
                });
            }
            return list;
        });
    public Task UpdateUserAsync(
        int id,
        string name,
        string cnic,
        string? password,
        string? confirmPassword,
        int role,
        string? empCode = null,
        int? departmentId = null,
        int missedMid = 0,
        int missedFinal = 0,
        string? department = null) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Users_Update", conn)
            {
                CommandType = CommandType.StoredProcedure
            };

            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            cmd.Parameters.Add("@name", SqlDbType.VarChar, 150).Value = name;
            cmd.Parameters.Add("@cnic", SqlDbType.VarChar, 30).Value = cnic;
            cmd.Parameters.Add("@password", SqlDbType.VarChar, 255).Value = (object?)password ?? DBNull.Value;
            cmd.Parameters.Add("@confirm_password", SqlDbType.VarChar, 255).Value = (object?)confirmPassword ?? DBNull.Value;
            cmd.Parameters.Add("@role", SqlDbType.Int).Value = role;
            cmd.Parameters.Add("@emp_code", SqlDbType.VarChar, 50).Value =
                string.IsNullOrWhiteSpace(empCode) ? DBNull.Value : empCode.Trim();
            cmd.Parameters.Add("@ua_dept", SqlDbType.VarChar, 150).Value =
                departmentId.HasValue && departmentId.Value > 0 ? departmentId.Value : DBNull.Value;
            cmd.Parameters.Add("@missed_mid", SqlDbType.Int).Value = missedMid;
            cmd.Parameters.Add("@missed_final", SqlDbType.Int).Value = missedFinal;
            cmd.Parameters.Add("@server_ip", SqlDbType.VarChar, 50).Value = DeviceNetworkHelper.GetLocalIpAddress();

            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });



    public Task SoftDeleteUserAsync(int id) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Users_SoftDelete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task AddUserAsync(
        int roleId,
        string name,
        string cnic,
        string password,
        string? serverIp,
        string? employeeNo,
        string? department,
        string? regNo,
        int? sessionId,
        int? degreeId,
        int? semesterId,
        int? addedByUserId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_User_Add", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.Add("@RoleId", SqlDbType.Int).Value = roleId;
            cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 150).Value = name.Trim();
            cmd.Parameters.Add("@Cnic", SqlDbType.NVarChar, 30).Value = cnic.Trim();
            cmd.Parameters.Add("@Password", SqlDbType.NVarChar, 200).Value = password;
            cmd.Parameters.Add("@ServerIp", SqlDbType.NVarChar, 50).Value = (object?)serverIp?.Trim() ?? DBNull.Value;
            cmd.Parameters.Add("@EmployeeNo", SqlDbType.NVarChar, 50).Value = (object?)employeeNo?.Trim() ?? DBNull.Value;
            cmd.Parameters.Add("@Department", SqlDbType.NVarChar, 150).Value = (object?)department?.Trim() ?? DBNull.Value;
            cmd.Parameters.Add("@RegNo", SqlDbType.NVarChar, 50).Value = (object?)regNo?.Trim() ?? DBNull.Value;
            cmd.Parameters.Add("@SessionId", SqlDbType.Int).Value = (object?)sessionId ?? DBNull.Value;
            cmd.Parameters.Add("@DegreeId", SqlDbType.Int).Value = (object?)degreeId ?? DBNull.Value;
            cmd.Parameters.Add("@SemesterId", SqlDbType.Int).Value = (object?)semesterId ?? DBNull.Value;
            cmd.Parameters.Add("@AddedBy", SqlDbType.Int).Value = (object?)addedByUserId ?? DBNull.Value;
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    internal Task InsertUnifiedUserAsync(
        string name,
        string cnicVal,
        string passVal,
        byte roleVal,
        string serverIp,
        int? addedById,
        object value1,
        object value2,
        object value3,
        object value4,
        object value5,
        object value6) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_User_InsertUnified", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@name", name?.Trim() ?? string.Empty);
            cmd.Parameters.AddWithValue("@cnic", cnicVal?.Trim() ?? string.Empty);
            cmd.Parameters.AddWithValue("@password", passVal ?? string.Empty);
            cmd.Parameters.AddWithValue("@role_id", roleVal);
            cmd.Parameters.AddWithValue("@server_ip", string.IsNullOrWhiteSpace(serverIp) ? DBNull.Value : serverIp.Trim());
            cmd.Parameters.AddWithValue("@added_by", (object?)addedById ?? (object?)UserSession.CurrentUser?.Id ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@param1", value1 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@param2", value2 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@param3", value3 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@param4", value4 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@param5", value5 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@param6", value6 ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    internal Task UpdateUnifiedUserAsync(
         int userId,
         string name,
         string cnic,
         string password,
         byte role,
         string serverIp,
         string? empCode = null,
         int? departmentId = null,
         int missedMid = 0,
         int missedFinal = 0) =>
         UpdateUserAsync(
             id: userId,
             name: name,
             cnic: cnic,
             password: string.IsNullOrWhiteSpace(password) ? null : password.Trim(),
             confirmPassword: string.IsNullOrWhiteSpace(password) ? null : password.Trim(),
             role: role,
             empCode: empCode,
             departmentId: departmentId,
             missedMid: missedMid,
             missedFinal: missedFinal);
    // -------------------- LOOKUPS (SESSION, EXAM, DEGREE, SEMESTER) ----------

    public Task<List<SessionModel>> GetAllSessionsAsync() =>
        RunDbAsync(async conn =>
        {
            var list = new List<SessionModel>();
            using var cmd = new SqlCommand("dbo.usp_Session_GetAll", conn) { CommandType = CommandType.StoredProcedure };
            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new SessionModel
                {
                    SessionId = reader.GetSafeInt32("Session_id"),
                    SessionName = reader.GetSafeString("Session_name")
                });
            }
            return list;
        });

    public Task InsertSessionAsync(string sessionName) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Session_Insert", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@session_name", sessionName);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task UpdateSessionAsync(int sessionId, string sessionName) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Session_Update", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@session_id", sessionId);
            cmd.Parameters.AddWithValue("@session_name", sessionName);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task DeleteSessionAsync(int sessionId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Session_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@session_id", sessionId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<List<ExamModel>> GetAllExamsAsync() =>
        RunDbAsync(async conn =>
        {
            var list = new List<ExamModel>();
            using var cmd = new SqlCommand("dbo.usp_Exam_GetAll", conn) { CommandType = CommandType.StoredProcedure };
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

    public Task InsertExamAsync(string examCode, string? examName, int? addedBy) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Exam_Insert", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@exam_code", examCode);
            cmd.Parameters.AddWithValue("@exam_name", (object?)examName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@added_by", (object?)addedBy ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task UpdateExamAsync(int examId, string examCode, string? examName) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Exam_Update", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@exam_id", examId);
            cmd.Parameters.AddWithValue("@exam_code", examCode);
            cmd.Parameters.AddWithValue("@exam_name", (object?)examName ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task DeleteExamAsync(int examId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Exam_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@exam_id", examId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<List<DegreeModel>> GetAllDegreesAsync() =>
        RunDbAsync(async conn =>
        {
            var list = new List<DegreeModel>();
            using var cmd = new SqlCommand("dbo.usp_Degree_GetAll", conn) { CommandType = CommandType.StoredProcedure };
            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new DegreeModel
                {
                    DegreeId = reader.GetSafeInt32("Degree_id"),
                    DegreeName = reader.GetSafeString("Degree_name")
                });
            }
            return list;
        });

    public Task InsertDegreeAsync(string degreeName) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Degree_Insert", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@degree_name", degreeName);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task UpdateDegreeAsync(int degreeId, string degreeName) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Degree_Update", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@degree_name", degreeName);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task DeleteDegreeAsync(int degreeId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Degree_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<List<SemesterModel>> GetAllSemestersAsync() =>
        RunDbAsync(async conn =>
        {
            var list = new List<SemesterModel>();
            using var cmd = new SqlCommand("dbo.usp_Semester_GetAll", conn) { CommandType = CommandType.StoredProcedure };
            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                int yearRaw = reader.GetSafeInt32("Year_no", -1);
                list.Add(new SemesterModel
                {
                    SemesterId = reader.GetSafeInt32("Semester_id"),
                    SemesterNo = reader.GetSafeByte("Semester_no"),
                    YearNo = yearRaw > 0 ? Convert.ToByte(yearRaw) : null
                });
            }
            return list;
        });

    public Task InsertSemesterAsync(byte semesterNo, byte? yearNo) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Semester_Insert", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@semester_no", semesterNo);
            cmd.Parameters.AddWithValue("@year_no", (object?)yearNo ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task UpdateSemesterAsync(int semesterId, byte semesterNo, byte yearNo) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Semester_Update", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            cmd.Parameters.AddWithValue("@semester_no", semesterNo);
            cmd.Parameters.AddWithValue("@year_no", yearNo);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task DeleteSemesterAsync(int semesterId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Semester_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    // -------------------- SUBJECTS & GROUPS ----------------------------------

    public Task<List<SubjectGroupModel>> GetAllSubjectGroupsAsync() =>
        RunDbAsync(async conn =>
        {
            var list = new List<SubjectGroupModel>();
            using var cmd = new SqlCommand("dbo.usp_SubjectGroup_GetAll", conn) { CommandType = CommandType.StoredProcedure };
            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new SubjectGroupModel
                {
                    GroupId = reader.GetSafeInt32("Group_id"),
                    GroupName = reader.GetSafeString("Group_name", "General")
                });
            }
            return list;
        });

    internal Task<List<SubjectGroupModel>> GetSubjectGroupsAsync() => GetAllSubjectGroupsAsync();

    public Task<List<SubjectModel>> GetSubjectsAsync(int? degreeId = null, int? semesterId = null) =>
        RunDbAsync(async conn =>
        {
            var list = new List<SubjectModel>();
            using var cmd = new SqlCommand("dbo.usp_Subject_GetByDegreeSemester", conn) { CommandType = CommandType.StoredProcedure };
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
                    CreditHours = reader.HasColumn("credit_hours")
                        ? reader.GetSafeInt32("credit_hours", 3)
                        : reader.GetSafeInt32("CreditHours", 3),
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

    public Task<List<SubjectModel>> GetAllSubjectsAsync() => GetSubjectsAsync(null, null);

    internal Task<List<SubjectModel>> GetActiveSubjectsAsync(int? degreeId, int? semesterId) =>
        GetSubjectsAsync(degreeId, semesterId);

    internal Task InsertSubjectByCreatorAsync(string subjectName, int? createdBy = null, int creditHours = 3) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Subject_Add", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@SubjectName", subjectName);
            cmd.Parameters.AddWithValue("@CreatedBy", (object?)createdBy ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@credit_hours", creditHours);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    internal Task InsertSubjectAsync(string subjectName, string v, int? createdBy = null, int creditHours = 3, int? id = null) =>
        InsertSubjectByCreatorAsync(subjectName.Trim(), createdBy, creditHours);

    internal Task InsertSubjectAsync(string subjectName, int degreeId, int semesterId, int creditHours = 3) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Subject_Insert", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@subject_name", subjectName.Trim());
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            cmd.Parameters.AddWithValue("@credit_hours", creditHours);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task UpdateSubjectAsync(int subjectId, string subjectName, string v, int? creditHours = null, int semesterId = 0) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Subject_Update", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@SubjectId", subjectId);
            cmd.Parameters.AddWithValue("@SubjectName", subjectName);
            if (creditHours.HasValue)
                cmd.Parameters.AddWithValue("@credit_hours", creditHours.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    internal Task UpdateSubjectWithCurriculumAsync(int subjectId, string subjectName, int degreeId, int semesterId, int? creditHours = null) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Subject_Update", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@subject_id", subjectId);
            cmd.Parameters.AddWithValue("@subject_name", subjectName.Trim());
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            if (creditHours.HasValue)
                cmd.Parameters.AddWithValue("@credit_hours", creditHours.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task DeleteSubjectAsync(int subjectId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Subject_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@SubjectId", subjectId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    // -------------------- TEACHERS & STUDENTS ADMIN MANAGEMENT ---------------

    public Task<List<TeacherModel>> GetAllTeachersAsync() =>
        RunDbAsync(async conn =>
        {
            var list = new List<TeacherModel>();
            using var cmd = new SqlCommand("dbo.usp_Teacher_GetAll", conn) { CommandType = CommandType.StoredProcedure };
            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new TeacherModel
                {
                    TeacherId = reader.GetSafeInt32("Teacher_id"),
                    EmployeeNo = reader.HasColumn("Employe_no")
                        ? reader.GetSafeString("Employe_no")
                        : reader.GetSafeString("Emp_code"),
                    Dept = reader.HasColumn("Dept")
                        ? reader.GetSafeString("Dept")
                        : reader.GetSafeString("Dept_id"),
                    Name = reader.HasColumn("Name")
                        ? reader.GetSafeString("Name")
                        : reader.GetSafeString("Teacher_name"),
                    Username = reader.HasColumn("Username")
                        ? reader.GetSafeString("Username")
                        : reader.GetSafeString("Email")
                });
            }
            return list;
        });

    public Task<int> InsertTeacherAsync(string empNo, string dept, string name, string username, string passwordHash) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Teacher_Insert", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@employee_no", empNo);
            cmd.Parameters.AddWithValue("@department", dept);
            cmd.Parameters.AddWithValue("@name", name);
            cmd.Parameters.AddWithValue("@username", username);
            cmd.Parameters.AddWithValue("@password_hash", passwordHash);
            var res = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return ToInt32Safe(res);
        });

    public Task UpdateTeacherAsync(int teacherId, string empNo, string dept, string name, string username, string? passwordHash) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Teacher_Update", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@teacher_id", teacherId);
            cmd.Parameters.AddWithValue("@employee_no", empNo);
            cmd.Parameters.AddWithValue("@department", dept);
            cmd.Parameters.AddWithValue("@name", name);
            cmd.Parameters.AddWithValue("@username", username);
            cmd.Parameters.AddWithValue("@password_hash", (object?)passwordHash ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task DeleteTeacherAsync(int teacherId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Teacher_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@teacher_id", teacherId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<List<StudentModel>> GetAllStudentsAsync() =>
        RunDbAsync(async conn =>
        {
            var list = new List<StudentModel>();
            using var cmd = new SqlCommand("dbo.usp_Student_GetAll", conn) { CommandType = CommandType.StoredProcedure };
            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new StudentModel
                {
                    StudentId = reader.GetSafeInt32("Student_id"),
                    RegNo = reader.GetSafeString("Reg_no"),
                    Name = reader.GetSafeString("Name"),
                    SessionId = reader.GetSafeInt32("Session_id"),
                    SessionName = reader.GetSafeString("Session_name"),
                    DegreeId = reader.GetSafeInt32("Degree_id"),
                    DegreeName = reader.GetSafeString("Degree_name"),
                    SemesterId = reader.GetSafeInt32("Semester_id"),
                    SemesterNo = reader.GetSafeByte("Semester_no")
                });
            }
            return list;
        });

    public Task<int> InsertStudentAsync(string? regNo, string name, int sessionId, int degreeId, int semesterId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Student_Insert", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@reg_no", (object?)regNo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@name", name);
            cmd.Parameters.AddWithValue("@session_id", sessionId);
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            var res = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return ToInt32Safe(res);
        });

    public Task UpdateStudentAsync(int studentId, string? regNo, string name, int sessionId, int degreeId, int semesterId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Student_Update", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@student_id", studentId);
            cmd.Parameters.AddWithValue("@reg_no", (object?)regNo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@name", name);
            cmd.Parameters.AddWithValue("@session_id", sessionId);
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task DeleteStudentAsync(int studentId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Student_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@student_id", studentId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task AssignStudentSubjectAsync(int studentId, int subjectId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_StudentSubject_Assign", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@student_id", studentId);
            cmd.Parameters.AddWithValue("@subject_id", subjectId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task AssignTeacherStudentAsync(int teacherId, int studentId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_TeacherStudent_Assign", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@teacher_id", teacherId);
            cmd.Parameters.AddWithValue("@student_id", studentId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    // -------------------- IP ADDRESSES ---------------------------------------

    public Task<List<IpAddressModel>> GetAllIpAddressesAsync() =>
        RunDbAsync(async conn =>
        {
            var list = new List<IpAddressModel>();
            using var cmd = new SqlCommand("dbo.usp_IpAddress_GetAll", conn) { CommandType = CommandType.StoredProcedure };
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

    public Task InsertIpAddressAsync(string ipAddress, int? addedBy) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_IpAddress_Insert", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@ip_address", ipAddress);
            cmd.Parameters.AddWithValue("@added_by", (object?)addedBy ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task UpdateIpAddressAsync(int ipId, string ipAddress) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_IpAddress_Update", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@ip_id", ipId);
            cmd.Parameters.AddWithValue("@ip_address", ipAddress);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task DeleteIpAddressAsync(int ipId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_IpAddress_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@ip_id", ipId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    // -------------------- SUBJECT ALLOCATION, RESULT COMPILATION, PAPER DETAIL & MONITORING

    public Task InsertSubjectAllocationAsync(
        int examId, int degreeId, int semesterId, int subjectId,
        int groupId, int teacherId, DateTime paperDate, TimeSpan startTime, int? addedBy) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_SubjectAllocation_Insert", conn) { CommandType = CommandType.StoredProcedure };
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

    public Task<List<SubjectAllocationModel>> SearchSubjectAllocationsAsync(int? examId = null, int? subjectId = null) =>
        RunDbAsync(async conn =>
        {
            var list = new List<SubjectAllocationModel>();
            using var cmd = new SqlCommand("dbo.usp_SubjectAllocation_Search", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@exam_id", (object?)examId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@subject_id", (object?)subjectId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            int sr = 1;
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                TimeSpan startTime = TimeSpan.Zero;
                if (reader.HasColumn("Paper_start_time") && !reader.IsDBNull(reader.GetOrdinal("Paper_start_time")))
                {
                    var rawTime = reader.GetValue(reader.GetOrdinal("Paper_start_time"));
                    if (rawTime is TimeSpan ts) startTime = ts;
                    else if (TimeSpan.TryParse(rawTime?.ToString(), out var parsed)) startTime = parsed;
                }

                bool isLocked = reader.HasColumn("Is_locked") &&
                                !reader.IsDBNull(reader.GetOrdinal("Is_locked")) &&
                                Convert.ToBoolean(reader.GetValue(reader.GetOrdinal("Is_locked")));

                list.Add(new SubjectAllocationModel
                {
                    SrNo = sr++,
                    AllocationId = reader.GetSafeInt32("Allocation_id"),
                    ExamCode = reader.GetSafeString("Exam_code"),
                    DegreeName = reader.GetSafeString("Degree_name"),
                    SemesterNo = reader.GetSafeByte("Semester_no"),
                    SubjectName = reader.GetSafeString("Subject_name"),
                    GroupName = reader.GetSafeString("Group_name", "General"),
                    TeacherName = reader.GetSafeString("Teacher_name"),
                    PaperDate = reader.GetSafeDateTime("Paper_date"),
                    PaperStartTime = startTime,
                    TotalQuestion = reader.GetSafeInt32("Total_question"),
                    AttemptedQuestion = reader.GetSafeInt32("Attempted_question"),
                    PpStatus = reader.GetSafeString("Pp_status"),
                    IsLocked = isLocked
                });
            }
            return list;
        });

    public Task ToggleSubjectAllocationLockAsync(int allocationId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_SubjectAllocation_ToggleLock", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@allocation_id", allocationId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task DeleteSubjectAllocationAsync(int allocationId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_SubjectAllocation_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@allocation_id", allocationId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<bool> AssignSubjectToTeacherSemesterAsync(int teacherId, int subjectId, int semesterId) =>
    AssignSubjectToTeacherSemesterAsync(teacherId, subjectId, semesterId, degreeId: null);

    public Task<bool> AssignSubjectToTeacherSemesterAsync(int teacherId, int subjectId, int semesterId, int? degreeId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.sp_AssignSubjectToTeacherSemester", conn)
            {
                CommandType = CommandType.StoredProcedure
            };
            cmd.Parameters.Add("@TeacherId", SqlDbType.Int).Value = teacherId;
            cmd.Parameters.Add("@SubjectId", SqlDbType.Int).Value = subjectId;
            cmd.Parameters.Add("@SemesterId", SqlDbType.Int).Value = semesterId;
            cmd.Parameters.Add("@DegreeId", SqlDbType.Int).Value = (object?)degreeId ?? DBNull.Value;

            var alreadyExistsParam = new SqlParameter("@AlreadyExists", SqlDbType.Bit)
            {
                Direction = ParameterDirection.Output
            };
            cmd.Parameters.Add(alreadyExistsParam);

            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);

            return alreadyExistsParam.Value is bool b && b ||
                   (alreadyExistsParam.Value != null && alreadyExistsParam.Value != DBNull.Value &&
                    Convert.ToInt32(alreadyExistsParam.Value) == 1);
        });

    public Task<List<CompiledResultModel>> CompileResultsAsync(
        int examId, int degreeId, int semesterId, int subjectId, int groupId, string resultType, int? compiledBy) =>
        RunDbAsync(async conn =>
        {
            var list = new List<CompiledResultModel>();
            using var cmd = new SqlCommand("dbo.usp_CompileResult_Process", conn) { CommandType = CommandType.StoredProcedure };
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
                    ResultId = reader.GetSafeInt32("Result_id"),
                    RegNo = reader.GetSafeString("Reg_no"),
                    StudentName = reader.GetSafeString("Student_name"),
                    ExamCode = reader.GetSafeString("Exam_code"),
                    DegreeName = reader.GetSafeString("Degree_name"),
                    SemesterNo = reader.GetSafeByte("Semester_no"),
                    SubjectName = reader.GetSafeString("Subject_name"),
                    GroupName = reader.GetSafeString("Group_name", "General"),
                    TotalMarks = reader.GetSafeInt32("Total_marks"),
                    ObtainedMarks = reader.GetSafeInt32("Obtained_marks"),
                    CorrectAnswers = reader.GetSafeInt32("Correct_answers"),
                    ResultType = reader.GetSafeString("Result_type")
                });
            }
            return list;
        });

    public Task<List<PaperDetailModel>> FilterPaperDetailsAsync(
        int? examId = null, int? degreeId = null, int? semesterId = null, int? subjectId = null, int? groupId = null) =>
        RunDbAsync(async conn =>
        {
            var list = new List<PaperDetailModel>();
            using var cmd = new SqlCommand("dbo.usp_PaperDetail_Filter", conn) { CommandType = CommandType.StoredProcedure };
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
                    PaperId = reader.GetSafeInt32("Paper_id"),
                    ExamCode = reader.GetSafeString("Exam_code"),
                    DegreeName = reader.GetSafeString("Degree_name"),
                    SemesterNo = reader.GetSafeByte("Semester_no"),
                    SubjectName = reader.GetSafeString("Subject_name"),
                    GroupName = reader.GetSafeString("Group_name", "General"),
                    TeacherName = reader.GetSafeString("Teacher_name", "Unassigned"),
                    TotalQuestions = reader.GetSafeInt32("Total_questions")
                });
            }
            return list;
        });

    public Task AddPaperDetailAsync(
        int examId,
        int degreeId,
        int semesterId,
        int subjectId,
        int groupId,
        int? sessionId = null,
        int? createdBy = null) =>
        RunDbAsync(async conn =>
        {
            int resolvedUserId = (createdBy is > 0)
                ? createdBy.Value
                : (UserSession.CurrentUser?.Id is > 0 ? UserSession.CurrentUser.Id : 1);

            using var cmd = new SqlCommand("dbo.usp_PaperDetail_Add", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@exam_id", examId);
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            cmd.Parameters.AddWithValue("@subject_id", subjectId);
            cmd.Parameters.AddWithValue("@group_id", groupId > 0 ? groupId : DBNull.Value);
            cmd.Parameters.AddWithValue("@session_id", (sessionId is > 0) ? sessionId.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@created_by", resolvedUserId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<List<UserMonitoringModel>> GetUsersMonitoringAsync(bool onlyCurrent) =>
        RunDbAsync(async conn =>
        {
            var list = new List<UserMonitoringModel>();
            using var cmd = new SqlCommand("dbo.usp_UsersMonitoring_Get", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@only_current", onlyCurrent ? 1 : 0);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            int sr = 1;
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new UserMonitoringModel
                {
                    SrNo = sr++,
                    LiveId = reader.GetSafeInt32("Live_id"),
                    DegreeName = reader.GetSafeString("Degree_name"),
                    SemesterNo = reader.GetSafeByte("Semester_no"),
                    SubjectName = reader.GetSafeString("Subject_name"),
                    StudentId = reader.GetSafeInt32("Student_id"),
                    RegNo = reader.GetSafeString("Reg_no"),
                    StudentName = reader.GetSafeString("Student_name"),
                    CorrectAnswer = reader.GetSafeInt32("Correct_answer")
                });
            }
            return list;
        });

    // =========================================================================
    // 2. TEACHER METHODS
    // =========================================================================

    public Task<TeacherModel?> GetTeacherByIdAsync(int teacherId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Teacher_GetById", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@teacher_id", teacherId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            if (await reader.ReadAsync().ConfigureAwait(false))
            {
                return new TeacherModel
                {
                    TeacherId = reader.GetSafeInt32("Teacher_id"),
                    EmployeeNo = reader.GetSafeString("Employe_no"),
                    Dept = reader.GetSafeString("Dept"),
                    Name = reader.GetSafeString("Name"),
                    Username = reader.GetSafeString("Username")
                };
            }
            return null;
        });

    public Task<(
        List<ExamModel> Exams,
        List<DegreeModel> Degrees,
        List<SemesterModel> Semesters,
        List<SubjectModel> Subjects,
        List<SubjectGroupModel> Groups
    )> GetTeacherAllocatedLookupsAsync(int teacherId) =>
        RunDbAsync(async conn =>
        {
            var exams = new List<ExamModel>();
            var degrees = new List<DegreeModel>();
            var semesters = new List<SemesterModel>();
            var subjects = new List<SubjectModel>();
            var groups = new List<SubjectGroupModel>();

            using var cmd = new SqlCommand("dbo.usp_Teacher_GetAllocatedLookups", conn)
            {
                CommandType = CommandType.StoredProcedure
            };
            cmd.Parameters.AddWithValue("@TeacherId", teacherId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                exams.Add(new ExamModel
                {
                    ExamId = reader.GetSafeInt32("Exam_id"),
                    ExamCode = reader.GetSafeString("Exam_code"),
                    ExamName = reader.GetSafeString("Exam_name")
                });
            }

            if (await reader.NextResultAsync().ConfigureAwait(false))
            {
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    degrees.Add(new DegreeModel
                    {
                        DegreeId = reader.GetSafeInt32("Degree_id"),
                        DegreeName = reader.GetSafeString("Degree_name")
                    });
                }
            }

            if (await reader.NextResultAsync().ConfigureAwait(false))
            {
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    semesters.Add(new SemesterModel
                    {
                        SemesterId = reader.GetSafeInt32("Semester_id"),
                        SemesterNo = reader.GetSafeByte("Semester_no")
                    });
                }
            }

            if (await reader.NextResultAsync().ConfigureAwait(false))
            {
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    subjects.Add(new SubjectModel
                    {
                        SubjectId = reader.GetSafeInt32("Subject_id"),
                        SubjectCode = reader.GetSafeString("Subject_code"),
                        SubjectName = reader.GetSafeString("Subject_name"),
                        DegreeId = reader.GetSafeInt32("Degree_id"),
                        SemesterId = reader.GetSafeInt32("Semester_id")
                    });
                }
            }

            if (await reader.NextResultAsync().ConfigureAwait(false))
            {
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    groups.Add(new SubjectGroupModel
                    {
                        GroupId = reader.GetSafeInt32("Group_id"),
                        GroupName = reader.GetSafeString("Group_name", "General")
                    });
                }
            }

            return (exams, degrees, semesters, subjects, groups);
        });

    public Task<List<StudentModel>> GetStudentsByTeacherAsync(int teacherId) =>
        RunDbAsync(async conn =>
        {
            var list = new List<StudentModel>();
            using var cmd = new SqlCommand("dbo.usp_TeacherStudent_GetStudentsByTeacher", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@teacher_id", teacherId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new StudentModel
                {
                    StudentId = reader.GetSafeInt32("Student_id"),
                    RegNo = reader.GetSafeString("Reg_no"),
                    Name = reader.GetSafeString("Name"),
                    DegreeName = reader.GetSafeString("Degree_name"),
                    SemesterNo = reader.GetSafeByte("Semester_no")
                });
            }
            return list;
        });

    public Task<int> CreatePaperAsync(int sessionId, int examId, int degreeId, int semesterId, int subjectId, int createdBy) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Paper_Create", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@session_id", sessionId);
            cmd.Parameters.AddWithValue("@exam_id", examId);
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            cmd.Parameters.AddWithValue("@subject_id", subjectId);
            cmd.Parameters.AddWithValue("@created_by", createdBy);

            var result = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return ToInt32Safe(result);
        });

    public Task<List<PaperModel>> GetPapersListAsync(int? sessionId = null, int? examId = null, int? degreeId = null, int? semesterId = null, int? subjectId = null, int? createdBy = null) =>
        RunDbAsync(async conn =>
        {
            var list = new List<PaperModel>();
            using var cmd = new SqlCommand("dbo.usp_Paper_GetList", conn) { CommandType = CommandType.StoredProcedure };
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
                    PaperId = reader.GetSafeInt32("Paper_id"),
                    SessionName = reader.GetSafeString("Session_name"),
                    ExamCode = reader.GetSafeString("Exam_code"),
                    DegreeName = reader.GetSafeString("Degree_name"),
                    SemesterNo = reader.GetSafeByte("Semester_no"),
                    SubjectName = reader.GetSafeString("Subject_name"),
                    CreatedByName = reader.GetSafeString("Created_by_name"),
                    CreatedAt = reader.GetSafeDateTime("Created_at"),
                    QuestionCount = reader.GetSafeInt32("Question_count")
                });
            }
            return list;
        });

    public Task DeletePaperAsync(int paperId, int? teacherId = null) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Paper_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@paper_id", paperId);
            cmd.Parameters.AddWithValue("@teacher_id", (object?)teacherId ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task InsertQuestionAsync(int paperId, string questionText, string optA, string optB, string optC, string optD, string correctOpt) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Question_Insert", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@paper_id", paperId);
            cmd.Parameters.AddWithValue("@question_text", questionText);
            cmd.Parameters.AddWithValue("@option_a", optA);
            cmd.Parameters.AddWithValue("@option_b", optB);
            cmd.Parameters.AddWithValue("@option_c", optC);
            cmd.Parameters.AddWithValue("@option_d", optD);
            cmd.Parameters.AddWithValue("@correct_option", correctOpt);
            await cmd.ExecuteScalarAsync().ConfigureAwait(false);
        });

    public Task UpdateQuestionAsync(int questionId, string questionText, string optA, string optB, string optC, string optD, string correctOpt) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Question_Update", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@question_id", questionId);
            cmd.Parameters.AddWithValue("@question_text", questionText);
            cmd.Parameters.AddWithValue("@option_a", optA);
            cmd.Parameters.AddWithValue("@option_b", optB);
            cmd.Parameters.AddWithValue("@option_c", optC);
            cmd.Parameters.AddWithValue("@option_d", optD);
            cmd.Parameters.AddWithValue("@correct_option", correctOpt);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task DeleteQuestionAsync(int questionId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Question_Delete", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@question_id", questionId);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<List<QuestionModel>> GetQuestionsByPaperTeacherAsync(int paperId) =>
        RunDbAsync(async conn =>
        {
            var list = new List<QuestionModel>();
            using var cmd = new SqlCommand("dbo.usp_Question_GetByPaper_Teacher", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@paper_id", paperId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new QuestionModel
                {
                    QuestionId = reader.GetSafeInt32("Question_id"),
                    PaperId = paperId,
                    QuestionText = reader.GetSafeString("Question_text"),
                    OptionA = reader.GetSafeString("Option_a"),
                    OptionB = reader.GetSafeString("Option_b"),
                    OptionC = reader.GetSafeString("Option_c"),
                    OptionD = reader.GetSafeString("Option_d"),
                    CorrectOption = reader.GetSafeString("Correct_option", "A")
                });
            }
            return list;
        });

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
            return ToInt32Safe(result);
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

    public Task<(int CreditHours, int RequiredMcqCount)> GetCreditHourInfoAsync(int degreeId, int semesterId, int subjectId)
    {
        return RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_CreditHour_GetBySelection", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@DegreeId", degreeId);
            cmd.Parameters.AddWithValue("@SemesterId", semesterId);
            cmd.Parameters.AddWithValue("@SubjectId", subjectId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            if (await reader.ReadAsync().ConfigureAwait(false))
            {
                int credits = reader.GetSafeInt32("CreditHours", 3);
                int requiredMcqs = reader.HasColumn("RequiredMcqCount")
                    ? reader.GetSafeInt32(
                        "RequiredMcqCount", ExamQuotaHelper.GetRequiredMcqCount(credits))
                    : ExamQuotaHelper.GetRequiredMcqCount(credits);
                return (credits, requiredMcqs);
            }

            return (3, 50);
        });
    }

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

    public Task<List<StudentQuestionDto>> GetTryRunQuestionsWithoutAnswersAsync(int paperAllocationId) =>
        GetShuffledQuestionsForStudentAsync(paperAllocationId);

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
            return ToInt32Safe(result);
        });

    public Task MarkPaperAttendanceAsync(int paperId, int? markedBy) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_TeacherPaper_MarkAttendance", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@PaperId", paperId);
            cmd.Parameters.AddWithValue("@MarkedBy", (object?)markedBy ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    // =========================================================================
    // 3. STUDENT METHODS
    // =========================================================================

    public Task<StudentModel?> GetStudentByIdAsync(int studentId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Student_GetById", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@student_id", studentId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            if (await reader.ReadAsync().ConfigureAwait(false))
            {
                return new StudentModel
                {
                    StudentId = reader.GetSafeInt32("Student_id"),
                    RegNo = reader.GetSafeString("Reg_no"),
                    Name = reader.GetSafeString("name"),
                    SessionId = reader.GetSafeInt32("Session_id"),
                    SessionName = reader.GetSafeString("Session_name"),
                    DegreeId = reader.GetSafeInt32("Degree_id"),
                    DegreeName = reader.GetSafeString("Degree_name"),
                    SemesterId = reader.GetSafeInt32("Semester_id"),
                    SemesterNo = reader.GetSafeByte("Semester_no")
                };
            }
            return null;
        });

    public Task<List<StudentAvailablePaperModel>> GetAvailablePapersForStudentAsync(int studentId) =>
        RunDbAsync(async conn =>
        {
            var list = new List<StudentAvailablePaperModel>();
            using var cmd = new SqlCommand("dbo.usp_Student_GetAvailablePapers", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@student_id", studentId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new StudentAvailablePaperModel
                {
                    PaperId = reader.GetSafeInt32("Paper_id"),
                    ExamCode = reader.GetSafeString("Exam_code"),
                    SubjectId = reader.GetSafeInt32("Subject_id"),
                    SubjectName = reader.GetSafeString("Subject_name")
                });
            }
            return list;
        });

    public Task<List<SubjectModel>> GetSubjectsByStudentAsync(int studentId) =>
        RunDbAsync(async conn =>
        {
            var list = new List<SubjectModel>();
            using var cmd = new SqlCommand("dbo.usp_StudentSubject_GetByStudent", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@student_id", studentId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new SubjectModel
                {
                    SubjectId = reader.GetSafeInt32("Subject_id"),
                    SubjectName = reader.GetSafeString("Subject_name")
                });
            }
            return list;
        });

    public Task<List<TeacherModel>> GetTeachersByStudentAsync(int studentId) =>
        RunDbAsync(async conn =>
        {
            var list = new List<TeacherModel>();
            using var cmd = new SqlCommand("dbo.usp_TeacherStudent_GetTeachersByStudent", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@student_id", studentId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new TeacherModel
                {
                    TeacherId = reader.GetSafeInt32("Teacher_id"),
                    EmployeeNo = reader.GetSafeString("Employe_no"),
                    Name = reader.GetSafeString("Name"),
                    Dept = reader.GetSafeString("Dept")
                });
            }
            return list;
        });

    public Task<ScheduledPaperInfo?> GetScheduledPaperForStudentAsync(
        int studentId, int sessionId, int examId, int degreeId, int semesterId, int subjectId) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_Student_GetScheduledPaper", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@student_id", studentId);
            cmd.Parameters.AddWithValue("@session_id", sessionId);
            cmd.Parameters.AddWithValue("@exam_id", examId);
            cmd.Parameters.AddWithValue("@degree_id", degreeId);
            cmd.Parameters.AddWithValue("@semester_id", semesterId);
            cmd.Parameters.AddWithValue("@subject_id", subjectId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            if (await reader.ReadAsync().ConfigureAwait(false))
            {
                bool isLocked = reader.HasColumn("Is_locked") &&
                                !reader.IsDBNull(reader.GetOrdinal("Is_locked")) &&
                                Convert.ToBoolean(reader.GetValue(reader.GetOrdinal("Is_locked")));

                if (!isLocked)
                    return null;

                DateTime paperDate = reader.GetSafeDateTime("Paper_date").Date;
                TimeSpan startTime = TimeSpan.Zero;
                if (reader.HasColumn("Paper_start_time") && !reader.IsDBNull(reader.GetOrdinal("Paper_start_time")))
                {
                    var rawTime = reader.GetValue(reader.GetOrdinal("Paper_start_time"));
                    if (rawTime is TimeSpan ts) startTime = ts;
                    else if (TimeSpan.TryParse(rawTime?.ToString(), out var parsed)) startTime = parsed;
                }

                int totalQuestions = reader.HasColumn("Total_question")
                    ? reader.GetSafeInt32("Total_question")
                    : reader.GetSafeInt32("Question_count");

                bool isAlreadyAttempted = reader.HasColumn("Is_attempted") &&
                                          !reader.IsDBNull(reader.GetOrdinal("Is_attempted")) &&
                                          Convert.ToBoolean(reader.GetValue(reader.GetOrdinal("Is_attempted")));

                return new ScheduledPaperInfo
                {
                    PaperAllocationId = reader.HasColumn("Allocation_id")
                        ? reader.GetSafeInt32("Allocation_id")
                        : reader.GetSafeInt32("Paper_id"),
                    SessionId = sessionId,
                    ExamId = examId,
                    DegreeId = degreeId,
                    SemesterId = semesterId,
                    SubjectId = subjectId,
                    SubjectName = reader.HasColumn("Subject_name") ? reader.GetSafeString("Subject_name") : string.Empty,
                    ScheduledStartDateTime = paperDate.Add(startTime),
                    TotalQuestions = totalQuestions,
                    IsLocked = isLocked,
                    IsAlreadyAttempted = isAlreadyAttempted
                };
            }
            return null;
        });

    public Task<List<StudentQuestionDto>> GetShuffledQuestionsForStudentAsync(int paperAllocationId) =>
        RunDbAsync(async conn =>
        {
            var list = new List<StudentQuestionDto>();
            using var cmd = new SqlCommand("dbo.sp_GetShuffledQuestionsForStudent", conn)
            {
                CommandType = CommandType.StoredProcedure
            };
            cmd.Parameters.AddWithValue("@PaperAllocationId", paperAllocationId);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                list.Add(new StudentQuestionDto
                {
                    QuestionId = reader.HasColumn("QuestionId")
                        ? reader.GetSafeInt32("QuestionId")
                        : reader.GetSafeInt32("Question_id"),
                    QuestionText = reader.HasColumn("QuestionText")
                        ? reader.GetSafeString("QuestionText")
                        : reader.GetSafeString("Question_text"),
                    OptionA = reader.HasColumn("OptionA")
                        ? reader.GetSafeString("OptionA")
                        : reader.GetSafeString("Option_a"),
                    OptionB = reader.HasColumn("OptionB")
                        ? reader.GetSafeString("OptionB")
                        : reader.GetSafeString("Option_b"),
                    OptionC = reader.HasColumn("OptionC")
                        ? reader.GetSafeString("OptionC")
                        : reader.GetSafeString("Option_c"),
                    OptionD = reader.HasColumn("OptionD")
                        ? reader.GetSafeString("OptionD")
                        : reader.GetSafeString("Option_d")
                });
            }

            // Shuffle using Fisher-Yates before returning
            var rng = Random.Shared;
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }

            return list;
        });

    public Task<int> StartStudentExamAttemptAsync(int studentId, int paperAllocationId, int totalQuestions) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.usp_StudentExamAttempt_Start", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@student_id", studentId);
            cmd.Parameters.AddWithValue("@paper_allocation_id", paperAllocationId);
            cmd.Parameters.AddWithValue("@total_questions", totalQuestions);

            var res = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return ToInt32Safe(res);
        });

    public Task SaveStudentQuestionAnswerAsync(
        int attemptId, int questionId, string? selectedOption, bool isTimedOut) =>
        RunDbAsync(async conn =>
        {
            string answerToSave = string.IsNullOrWhiteSpace(selectedOption)
                ? string.Empty
                : selectedOption.Trim().ToUpperInvariant();

            using var cmd = new SqlCommand("dbo.usp_StudentAnswer_Save", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@attempt_id", attemptId);
            cmd.Parameters.AddWithValue("@question_id", questionId);
            cmd.Parameters.AddWithValue("@selected_option", answerToSave);
            cmd.Parameters.AddWithValue("@is_timed_out", isTimedOut ? 1 : 0);

            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        });

    public Task<ExamResultSummary> SubmitAndGradeExamAsync(int attemptId, int totalQuestions) =>
        RunDbAsync(async conn =>
        {
            using var cmd = new SqlCommand("dbo.sp_SubmitAndGradeExam", conn)
            {
                CommandType = CommandType.StoredProcedure
            };
            cmd.Parameters.AddWithValue("@AttemptId", attemptId);
            cmd.Parameters.AddWithValue("@TotalQuestions", totalQuestions);

            using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
            int score = 0;
            int reportedTotal = totalQuestions;

            if (await reader.ReadAsync().ConfigureAwait(false))
            {
                score = reader.HasColumn("Score")
                    ? reader.GetSafeInt32("Score")
                    : ToInt32Safe(reader.GetValue(0));

                if (reader.HasColumn("TotalQuestions"))
                    reportedTotal = reader.GetSafeInt32("TotalQuestions", totalQuestions);
            }

            return new ExamResultSummary
            {
                Score = score,
                TotalQuestions = reportedTotal > 0 ? reportedTotal : totalQuestions
            };
        });

    public Task<List<StudentEnrolledExamItem>> GetStudentEnrolledExamsAsync(int studentId)
    {
        return RunDbAsync(async conn =>
        {
            var list = new List<StudentEnrolledExamItem>();

            try
            {
                using var cmd = new SqlCommand("dbo.sp_GetStudentDashboardEnrolledExams", conn)
                {
                    CommandType = CommandType.StoredProcedure
                };
                cmd.Parameters.AddWithValue("@StudentId", studentId);

                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    DateTime? scheduledStart = null;
                    if (reader.HasColumn("ScheduledStartDateTime") &&
                        !reader.IsDBNull(reader.GetOrdinal("ScheduledStartDateTime")))
                    {
                        scheduledStart = Convert.ToDateTime(reader.GetValue(reader.GetOrdinal("ScheduledStartDateTime")));
                    }

                    list.Add(new StudentEnrolledExamItem
                    {
                        SubjectId = reader.GetSafeInt32("SubjectId"),
                        SubjectName = reader.GetSafeString("SubjectName"),
                        PaperAllocationId = reader.GetSafeInt32("PaperAllocationId"),
                        SessionId = reader.GetSafeInt32("SessionId"),
                        ExamId = reader.GetSafeInt32("ExamId"),
                        ExamCode = reader.GetSafeString("ExamCode", "N/A"),
                        DegreeId = reader.GetSafeInt32("DegreeId"),
                        SemesterId = reader.GetSafeInt32("SemesterId"),
                        ScheduledStartDateTime = scheduledStart,
                        TotalQuestions = reader.GetSafeInt32("TotalQuestions"),
                        IsPaperScheduled = reader.HasColumn("IsPaperScheduled") &&
                                           !reader.IsDBNull(reader.GetOrdinal("IsPaperScheduled")) &&
                                           Convert.ToBoolean(reader.GetValue(reader.GetOrdinal("IsPaperScheduled"))),
                        AlreadyAttempted = reader.HasColumn("AlreadyAttempted") &&
                                           !reader.IsDBNull(reader.GetOrdinal("AlreadyAttempted")) &&
                                           Convert.ToBoolean(reader.GetValue(reader.GetOrdinal("AlreadyAttempted")))
                    });
                }

                return list;
            }
            catch (SqlException ex) when (ex.Number == 2812) // Stored procedure not yet created
            {
                // Fallback using existing stored procedures so enrolled subjects still display
                var subjects = new List<(int SubjectId, string SubjectName)>();
                using (var subCmd = new SqlCommand("dbo.usp_StudentSubject_GetByStudent", conn)
                {
                    CommandType = CommandType.StoredProcedure
                })
                {
                    subCmd.Parameters.AddWithValue("@student_id", studentId);
                    using var subReader = await subCmd.ExecuteReaderAsync().ConfigureAwait(false);
                    while (await subReader.ReadAsync().ConfigureAwait(false))
                    {
                        subjects.Add((
                            subReader.GetSafeInt32("Subject_id"),
                            subReader.GetSafeString("Subject_name")));
                    }
                }

                var paperBySubject = new Dictionary<int, (int PaperId, string ExamCode)>();
                using (var papCmd = new SqlCommand("dbo.usp_Student_GetAvailablePapers", conn)
                {
                    CommandType = CommandType.StoredProcedure
                })
                {
                    papCmd.Parameters.AddWithValue("@student_id", studentId);
                    using var papReader = await papCmd.ExecuteReaderAsync().ConfigureAwait(false);
                    while (await papReader.ReadAsync().ConfigureAwait(false))
                    {
                        int subId = papReader.GetSafeInt32("Subject_id");
                        if (!paperBySubject.ContainsKey(subId))
                        {
                            paperBySubject[subId] = (
                                papReader.GetSafeInt32("Paper_id"),
                                papReader.GetSafeString("Exam_code", "N/A"));
                        }
                    }
                }

                foreach (var sub in subjects)
                {
                    bool hasPaper = paperBySubject.TryGetValue(sub.SubjectId, out var pInfo);
                    list.Add(new StudentEnrolledExamItem
                    {
                        SubjectId = sub.SubjectId,
                        SubjectName = sub.SubjectName,
                        PaperAllocationId = hasPaper ? pInfo.PaperId : 0,
                        ExamCode = hasPaper ? pInfo.ExamCode : "N/A",
                        IsPaperScheduled = hasPaper,
                        AlreadyAttempted = false,
                        ScheduledStartDateTime = null
                    });
                }

                return list;
            }
        });
    }

    public Task<List<TeacherAllocationScopeModel>> GetTeacherAllocatedScopesAsync(int teacherId) =>
         RunDbAsync(async conn =>
         {
             var scopes = new List<TeacherAllocationScopeModel>();

             try
             {
                 using var cmd = new SqlCommand("dbo.sp_GetTeacherAllocatedScopes", conn)
                 {
                     CommandType = CommandType.StoredProcedure
                 };
                 cmd.Parameters.Add("@TeacherId", SqlDbType.Int).Value = teacherId;

                 using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                 while (await reader.ReadAsync().ConfigureAwait(false))
                 {
                     int rawGroupId = reader.HasColumn("GroupId")
                         ? reader.GetSafeInt32("GroupId", -1)
                         : reader.GetSafeInt32("Group_id", -1);

                     scopes.Add(new TeacherAllocationScopeModel
                     {
                         AllocationId = reader.HasColumn("AllocationId")
                             ? reader.GetSafeInt32("AllocationId")
                             : reader.GetSafeInt32("Allocation_id"),
                         TeacherId = reader.HasColumn("TeacherId")
                             ? reader.GetSafeInt32("TeacherId", teacherId)
                             : reader.GetSafeInt32("Teacher_id", teacherId),
                         DegreeId = reader.HasColumn("DegreeId")
                             ? reader.GetSafeInt32("DegreeId")
                             : reader.GetSafeInt32("Degree_id"),
                         DegreeName = reader.HasColumn("DegreeName")
                             ? reader.GetSafeString("DegreeName")
                             : reader.GetSafeString("Degree_name"),
                         SemesterId = reader.HasColumn("SemesterId")
                             ? reader.GetSafeInt32("SemesterId")
                             : reader.GetSafeInt32("Semester_id"),
                         SemesterNo = reader.HasColumn("SemesterNo")
                             ? reader.GetSafeByte("SemesterNo")
                             : reader.GetSafeByte("Semester_no"),
                         SubjectId = reader.HasColumn("SubjectId")
                             ? reader.GetSafeInt32("SubjectId")
                             : reader.GetSafeInt32("Subject_id"),
                         SubjectCode = reader.HasColumn("SubjectCode")
                             ? reader.GetSafeString("SubjectCode")
                             : reader.GetSafeString("Subject_code"),
                         SubjectName = reader.HasColumn("SubjectName")
                             ? reader.GetSafeString("SubjectName")
                             : reader.GetSafeString("Subject_name"),
                         GroupId = rawGroupId > 0 ? rawGroupId : null,
                         GroupName = reader.HasColumn("GroupName")
                             ? reader.GetSafeString("GroupName", "General")
                             : reader.GetSafeString("Group_name", "General")
                     });
                 }

                 return scopes;
             }
             catch (SqlException ex) when (ex.Number == 2812)
             {
                 var (_, degrees, semesters, subjects, groups) =
                     await GetTeacherAllocatedLookupsAsync(teacherId).ConfigureAwait(false);

                 var degreeMap = degrees.ToDictionary(d => d.DegreeId, d => d.DegreeName);
                 var semesterMap = semesters.ToDictionary(s => s.SemesterId, s => s.SemesterNo);

                 foreach (var sub in subjects)
                 {
                     int degId = sub.DegreeId;
                     int semId = sub.SemesterId;

                     if (degId <= 0 || semId <= 0)
                         continue;

                     string degName = degreeMap.TryGetValue(degId, out var dn) ? dn : sub.DegreeName;
                     byte semNo = semesterMap.TryGetValue(semId, out var sn) ? sn : sub.SemesterNo;

                     if (groups.Count > 0)
                     {
                         foreach (var grp in groups)
                         {
                             scopes.Add(new TeacherAllocationScopeModel
                             {
                                 TeacherId = teacherId,
                                 DegreeId = degId,
                                 DegreeName = degName,
                                 SemesterId = semId,
                                 SemesterNo = semNo,
                                 SubjectId = sub.SubjectId,
                                 SubjectCode = sub.SubjectCode,
                                 SubjectName = sub.SubjectName,
                                 GroupId = grp.GroupId,
                                 GroupName = grp.GroupName
                             });
                         }
                     }
                     else
                     {
                         scopes.Add(new TeacherAllocationScopeModel
                         {
                             TeacherId = teacherId,
                             DegreeId = degId,
                             DegreeName = degName,
                             SemesterId = semId,
                             SemesterNo = semNo,
                             SubjectId = sub.SubjectId,
                             SubjectCode = sub.SubjectCode,
                             SubjectName = sub.SubjectName,
                             GroupId = null,
                             GroupName = "General"
                         });
                     }
                 }

                 var papers = await GetTeacherPapersAsync(teacherId).ConfigureAwait(false);
                 foreach (var p in papers)
                 {
                     bool exists = scopes.Any(s =>
                         s.DegreeId == p.DegreeId &&
                         s.SemesterId == p.SemesterId &&
                         s.SubjectId == p.SubjectId &&
                         s.GroupId == p.GroupId);

                     if (!exists)
                     {
                         scopes.Add(new TeacherAllocationScopeModel
                         {
                             TeacherId = teacherId,
                             DegreeId = p.DegreeId,
                             DegreeName = p.DegreeName,
                             SemesterId = p.SemesterId,
                             SemesterNo = p.SemesterNo,
                             SubjectId = p.SubjectId,
                             SubjectName = p.SubjectName,
                             GroupId = p.GroupId,
                             GroupName = string.IsNullOrWhiteSpace(p.GroupName) ? "General" : p.GroupName
                         });
                     }
                 }

                 return scopes;
             }
         });

    public Task<List<EditableQuestionModel>> GetPaperQuestionsAsync(int paperId) =>
        GetPaperQuestionsForEditAsync(paperId);

    internal async Task InsertSubjectAsync(string v1, string v2, int creditHours, int? id)
    {
        throw new NotImplementedException();
    }
}

public class ScheduledPaperInfo
{
    public int PaperAllocationId { get; internal set; }
    public int SessionId { get; internal set; }
    public int ExamId { get; internal set; }
    public int DegreeId { get; internal set; }
    public int SemesterId { get; internal set; }
    public int SubjectId { get; internal set; }
    public string SubjectName { get; internal set; }
    public DateTime ScheduledStartDateTime { get; internal set; }
    public int TotalQuestions { get; internal set; }
    public bool IsLocked { get; internal set; }
    public bool IsAlreadyAttempted { get; internal set; }
}

public class StudentQuestionDto
{
    public int QuestionId { get; internal set; }
    public string QuestionText { get; internal set; }
    public string OptionA { get; internal set; }
    public string OptionB { get; internal set; }
    public string OptionC { get; internal set; }
    public string OptionD { get; internal set; }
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
        if (reader.IsDBNull(ord)) return fallback;
        return Convert.ToString(reader.GetValue(ord)) ?? fallback;
    }

    public static DateTime GetSafeDateTime(this SqlDataReader reader, string columnName)
    {
        if (!reader.HasColumn(columnName)) return DateTime.Now;
        int ord = reader.GetOrdinal(columnName);
        if (reader.IsDBNull(ord)) return DateTime.Now;
        var val = reader.GetValue(ord);
        return val is DateTime dt ? dt : Convert.ToDateTime(val);
    }

    public static int GetSafeInt32(this SqlDataReader reader, string columnName, int defaultValue = 0)
    {
        if (!reader.HasColumn(columnName)) return defaultValue;
        int ordinal = reader.GetOrdinal(columnName);
        if (reader.IsDBNull(ordinal)) return defaultValue;
        return Convert.ToInt32(reader.GetValue(ordinal));
    }

    public static byte GetSafeByte(this SqlDataReader reader, string columnName, byte fallback = 0)
    {
        if (!reader.HasColumn(columnName)) return fallback;
        int ord = reader.GetOrdinal(columnName);
        if (reader.IsDBNull(ord)) return fallback;
        return Convert.ToByte(reader.GetValue(ord));
    }
}