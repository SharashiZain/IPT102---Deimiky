using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using MathPlayground.Models;

namespace MathPlayground.Data
{
    public class SchoolRepository
    {
        private readonly string connectionString = ConfigurationManager.ConnectionStrings["SchoolDb"].ConnectionString;

        public void Initialize()
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            var databaseName = builder.InitialCatalog;
            builder.InitialCatalog = "master";
            using (var masterConnection = new SqlConnection(builder.ConnectionString))
            {
                masterConnection.Open();
                using (var command = masterConnection.CreateCommand())
                {
                    command.CommandText = "IF DB_ID(@databaseName) IS NULL CREATE DATABASE [DeimikyAppDb]";
                    command.Parameters.AddWithValue("@databaseName", databaseName);
                    command.ExecuteNonQuery();
                }
            }

            using (var connection = new SqlConnection(connectionString))
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
IF OBJECT_ID('dbo.Users') IS NULL CREATE TABLE dbo.Users (Id INT IDENTITY PRIMARY KEY, FullName NVARCHAR(120) NOT NULL, Email NVARCHAR(255) NOT NULL UNIQUE, PasswordHash NVARCHAR(400) NOT NULL, Role NVARCHAR(20) NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.Classes') IS NULL CREATE TABLE dbo.Classes (Id INT IDENTITY PRIMARY KEY, Name NVARCHAR(120) NOT NULL, TeacherId INT NOT NULL REFERENCES dbo.Users(Id));
IF OBJECT_ID('dbo.Students') IS NULL CREATE TABLE dbo.Students (Id INT IDENTITY PRIMARY KEY, FullName NVARCHAR(120) NOT NULL, Age INT NULL, ClassId INT NULL REFERENCES dbo.Classes(Id), ParentId INT NULL REFERENCES dbo.Users(Id), Difficulty NVARCHAR(20) NOT NULL DEFAULT 'Medium');
IF COL_LENGTH('dbo.Students', 'Age') IS NULL ALTER TABLE dbo.Students ADD Age INT NULL;
IF OBJECT_ID('dbo.Assessments') IS NULL CREATE TABLE dbo.Assessments (Id INT IDENTITY PRIMARY KEY, StudentId INT NOT NULL REFERENCES dbo.Students(Id), Name NVARCHAR(40) NOT NULL, Score INT NOT NULL, Total INT NOT NULL, TakenAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.Achievements') IS NULL CREATE TABLE dbo.Achievements (Id INT IDENTITY PRIMARY KEY, StudentId INT NOT NULL REFERENCES dbo.Students(Id), Title NVARCHAR(160) NOT NULL, EarnedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.TeacherStudents', 'V') IS NULL EXEC('CREATE VIEW dbo.TeacherStudents AS SELECT Id, FullName, Age, ClassId, Difficulty FROM dbo.Students WHERE ClassId IS NOT NULL');
IF OBJECT_ID('dbo.ParentStudents', 'V') IS NULL EXEC('CREATE VIEW dbo.ParentStudents AS SELECT Id, FullName, Age, ParentId, Difficulty FROM dbo.Students WHERE ParentId IS NOT NULL');
IF OBJECT_ID('dbo.TeacherStudents', 'V') IS NOT NULL EXEC('ALTER VIEW dbo.TeacherStudents AS SELECT Id, FullName, Age, ClassId, Difficulty FROM dbo.Students WHERE ClassId IS NOT NULL');
IF OBJECT_ID('dbo.ParentStudents', 'V') IS NOT NULL EXEC('ALTER VIEW dbo.ParentStudents AS SELECT Id, FullName, Age, ParentId, Difficulty FROM dbo.Students WHERE ParentId IS NOT NULL');";
                    command.ExecuteNonQuery();
                }
            }
        }

        public int Register(string fullName, string email, string password, string role)
        {
            var salt = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(salt);
            var hash = new Rfc2898DeriveBytes(password, salt, 100000).GetBytes(32);
            var encodedPassword = Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(hash);

            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand("INSERT INTO Users (FullName, Email, PasswordHash, Role) OUTPUT INSERTED.Id VALUES (@name, @email, @password, @role)", connection))
            {
                command.Parameters.AddWithValue("@name", fullName);
                command.Parameters.AddWithValue("@email", email.ToLowerInvariant());
                command.Parameters.AddWithValue("@password", encodedPassword);
                command.Parameters.AddWithValue("@role", role);
                connection.Open();
                var userId = (int)command.ExecuteScalar();
                if (role == "Teacher")
                {
                    using (var classCommand = new SqlCommand("INSERT INTO Classes (Name, TeacherId) VALUES (@name, @teacher)", connection))
                    {
                        classCommand.Parameters.AddWithValue("@name", fullName + "'s Class");
                        classCommand.Parameters.AddWithValue("@teacher", userId);
                        classCommand.ExecuteNonQuery();
                    }
                }
                return userId;
            }
        }

        public UserAccount FindUser(string email, string password)
        {
            const string sql = "SELECT Id, FullName, PasswordHash, Role FROM Users WHERE Email = @email";
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@email", email.ToLowerInvariant());
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read() || !VerifyPassword(password, reader.GetString(2))) return null;
                    return new UserAccount { Id = reader.GetInt32(0), FullName = reader.GetString(1), Role = reader.GetString(3) };
                }
            }
        }

        public TeacherDashboardViewModel GetTeacherDashboard(int teacherId)
        {
            var model = new TeacherDashboardViewModel { Students = new List<DashboardStudent>() };
            using (var connection = new SqlConnection(connectionString))
            {
                connection.Open();
                using (var classCommand = new SqlCommand("SELECT TOP 1 Id, Name FROM Classes WHERE TeacherId = @teacher", connection))
                {
                    classCommand.Parameters.AddWithValue("@teacher", teacherId);
                    using (var reader = classCommand.ExecuteReader())
                    {
                        if (!reader.Read()) return model;
                        model.ClassName = reader.GetString(1);
                        var classId = reader.GetInt32(0);
                        reader.Close();
                        LoadStudents(connection, model.Students, "ClassId", classId);
                    }
                }
            }
            CalculateTotals(model);
            return model;
        }

        public void AddStudent(string name, int? age, int userId, string role)
        {
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand("INSERT INTO Students (FullName, Age, ClassId, ParentId) VALUES (@name, @age, @classId, @parentId)", connection))
            {
                connection.Open();
                command.Parameters.AddWithValue("@name", name);
                command.Parameters.AddWithValue("@age", (object)age ?? DBNull.Value);
                command.Parameters.AddWithValue("@classId", role == "Teacher" ? (object)GetClassId(connection, userId) : DBNull.Value);
                command.Parameters.AddWithValue("@parentId", role == "Parent" ? (object)userId : DBNull.Value);
                command.ExecuteNonQuery();
            }
        }

        public void UpdateStudent(int studentId, string name, int? age, string difficulty, int userId, string role)
        {
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(@"UPDATE Students SET FullName = @name, Age = @age, Difficulty = @difficulty
WHERE Id = @student AND ((@role = 'Parent' AND ParentId = @user) OR (@role = 'Teacher' AND ClassId IN (SELECT Id FROM Classes WHERE TeacherId = @user)))", connection))
            {
                command.Parameters.AddWithValue("@name", name);
                command.Parameters.AddWithValue("@age", (object)age ?? DBNull.Value);
                command.Parameters.AddWithValue("@difficulty", difficulty);
                command.Parameters.AddWithValue("@student", studentId);
                command.Parameters.AddWithValue("@user", userId);
                command.Parameters.AddWithValue("@role", role);
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        public void DeleteStudent(int studentId, int userId, string role)
        {
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(@"DELETE FROM Students
WHERE Id = @student AND ((@role = 'Parent' AND ParentId = @user) OR (@role = 'Teacher' AND ClassId IN (SELECT Id FROM Classes WHERE TeacherId = @user)))", connection))
            {
                command.Parameters.AddWithValue("@student", studentId);
                command.Parameters.AddWithValue("@user", userId);
                command.Parameters.AddWithValue("@role", role);
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        private int GetClassId(SqlConnection connection, int teacherId)
        {
            using (var command = new SqlCommand("SELECT TOP 1 Id FROM Classes WHERE TeacherId = @teacher", connection))
            {
                command.Parameters.AddWithValue("@teacher", teacherId);
                return Convert.ToInt32(command.ExecuteScalar());
            }
        }

        public ParentDashboardViewModel GetParentDashboard(int parentId)
        {
            var model = new ParentDashboardViewModel { Children = new List<DashboardStudent>() };
            using (var connection = new SqlConnection(connectionString))
            {
                connection.Open();
                LoadStudents(connection, model.Children, "ParentId", parentId);
            }
            var scores = model.Children.SelectMany(child => child.Scores).ToList();
            model.AverageScore = scores.Count == 0 ? 0 : Math.Round(scores.Average(score => score.Total == 0 ? 0 : score.Score * 100.0 / score.Total), 1);
            model.AchievementCount = model.Children.Sum(child => child.AchievementCount);
            return model;
        }

        private void LoadStudents(SqlConnection connection, List<DashboardStudent> students, string ownerColumn, int ownerId)
        {
            var source = ownerColumn == "ClassId" ? "TeacherStudents" : "ParentStudents";
            using (var command = new SqlCommand("SELECT Id, FullName, Age, Difficulty FROM " + source + " WHERE " + ownerColumn + " = @owner ORDER BY FullName", connection))
            {
                command.Parameters.AddWithValue("@owner", ownerId);
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read()) students.Add(new DashboardStudent { Id = reader.GetInt32(0), Name = reader.GetString(1), Age = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2), Difficulty = reader.GetString(3), Scores = new List<ScoreSummary>() });
                }
            }
            foreach (var student in students)
            {
                using (var command = new SqlCommand("SELECT Name, Score, Total FROM Assessments WHERE StudentId = @student ORDER BY TakenAt", connection))
                {
                    command.Parameters.AddWithValue("@student", student.Id);
                    using (var reader = command.ExecuteReader()) while (reader.Read()) student.Scores.Add(new ScoreSummary { Assessment = reader.GetString(0), Score = reader.GetInt32(1), Total = reader.GetInt32(2) });
                }
                using (var command = new SqlCommand("SELECT COUNT(*) FROM Achievements WHERE StudentId = @student", connection))
                {
                    command.Parameters.AddWithValue("@student", student.Id);
                    student.AchievementCount = (int)command.ExecuteScalar();
                }
            }
        }

        private static void CalculateTotals(TeacherDashboardViewModel model)
        {
            var scores = model.Students.SelectMany(s => s.Scores).ToList();
            model.AverageScore = scores.Count == 0 ? 0 : Math.Round(scores.Average(s => s.Total == 0 ? 0 : s.Score * 100.0 / s.Total), 1);
            model.CertificateCount = model.Students.Sum(s => s.AchievementCount);
        }

        private static bool VerifyPassword(string password, string stored)
        {
            var parts = stored.Split(':');
            if (parts.Length != 2) return false;
            var salt = Convert.FromBase64String(parts[0]);
            var expected = Convert.FromBase64String(parts[1]);
            var actual = new Rfc2898DeriveBytes(password, salt, 100000).GetBytes(32);
            return actual.SequenceEqual(expected);
        }
    }

    public class UserAccount
    {
        public int Id { get; set; }
        public string FullName { get; set; }
        public string Role { get; set; }
    }
}
