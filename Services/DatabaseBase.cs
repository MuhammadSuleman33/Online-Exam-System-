using Microsoft.Data.SqlClient;
using Online_Exam.Models;
using System.Data;

namespace Online_Exam.Services
{
    public class DatabaseBase
    {
        private static readonly string _connectionString =
            "Server=tcp:db90535.public.databaseasp.net,1433;Database=db90535;" +
            "User Id=db90535;Password=jM?6K5m=3-Dz;" +
            "Encrypt=True;TrustServerCertificate=True;Connection Timeout=30;";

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

        public static Task<List<SemesterOptionModel>> GetMatchingSemestersForTeacherSubjectAsync(int subjectId, int teacherId)
        {
            return RunDbAsync(async conn =>
            {
                List<SemesterOptionModel> results = new List<SemesterOptionModel>();
                using var cmd = new SqlCommand("dbo.sp_GetMatchingSemestersForTeacherSubject", conn)
                {
                    CommandType = CommandType.StoredProcedure
                };
                cmd.Parameters.Add("@SubjectId", SqlDbType.Int).Value = subjectId;
                cmd.Parameters.Add("@TeacherId", SqlDbType.Int).Value = teacherId;

                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    int semNo = reader.GetSafeInt32("SemesterNo");
                    int semId = reader.HasColumn("SemesterId") ? reader.GetSafeInt32("SemesterId", semNo) : semNo;
                    results.Add(new SemesterOptionModel
                    {
                        SemesterId = semId,
                        SemesterNo = semNo
                    });
                }
                return results;
            });
        }
    }
}