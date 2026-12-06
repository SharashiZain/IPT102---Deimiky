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

        private static string NormalizeCourse(string course)
        {
            return string.Equals(course, "Numbers", StringComparison.OrdinalIgnoreCase) ? "Counting" : course;
        }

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
IF OBJECT_ID('dbo.Users') IS NULL CREATE TABLE dbo.Users (Id INT IDENTITY PRIMARY KEY, FullName NVARCHAR(120) NOT NULL, Email NVARCHAR(255) NOT NULL UNIQUE, PasswordHash NVARCHAR(400) NOT NULL, Role NVARCHAR(20) NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), ProfileImageFileName NVARCHAR(100) NULL);
IF COL_LENGTH('dbo.Users', 'IsActive') IS NULL ALTER TABLE dbo.Users ADD IsActive BIT NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT 1;
IF COL_LENGTH('dbo.Users', 'ProfileImageFileName') IS NULL ALTER TABLE dbo.Users ADD ProfileImageFileName NVARCHAR(100) NULL;
IF OBJECT_ID('dbo.AssessmentGenerationLogs') IS NULL CREATE TABLE dbo.AssessmentGenerationLogs (JobId NVARCHAR(32) PRIMARY KEY, OwnerId INT NOT NULL REFERENCES dbo.Users(Id), AssessmentTitle NVARCHAR(150) NOT NULL, ModelName NVARCHAR(80) NOT NULL, Status NVARCHAR(20) NOT NULL, Progress INT NOT NULL DEFAULT 0, ErrorMessage NVARCHAR(1000) NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), CompletedAt DATETIME2 NULL);
IF OBJECT_ID('dbo.Classes') IS NULL CREATE TABLE dbo.Classes (Id INT IDENTITY PRIMARY KEY, Name NVARCHAR(120) NOT NULL, TeacherId INT NOT NULL REFERENCES dbo.Users(Id));
IF OBJECT_ID('dbo.Students') IS NULL CREATE TABLE dbo.Students (Id INT IDENTITY PRIMARY KEY, FullName NVARCHAR(120) NOT NULL, Age INT NULL, ClassId INT NULL REFERENCES dbo.Classes(Id), ParentId INT NULL REFERENCES dbo.Users(Id), Difficulty NVARCHAR(20) NOT NULL DEFAULT 'Medium');
IF COL_LENGTH('dbo.Students', 'Age') IS NULL ALTER TABLE dbo.Students ADD Age INT NULL;
IF OBJECT_ID('dbo.Assessments') IS NULL CREATE TABLE dbo.Assessments (Id INT IDENTITY PRIMARY KEY, StudentId INT NOT NULL REFERENCES dbo.Students(Id), Name NVARCHAR(40) NOT NULL, Score INT NOT NULL, Total INT NOT NULL, TakenAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.Achievements') IS NULL CREATE TABLE dbo.Achievements (Id INT IDENTITY PRIMARY KEY, StudentId INT NOT NULL REFERENCES dbo.Students(Id), Title NVARCHAR(160) NOT NULL, EarnedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.Materials') IS NULL CREATE TABLE dbo.Materials (Id INT IDENTITY PRIMARY KEY, OwnerId INT NOT NULL REFERENCES dbo.Users(Id), Title NVARCHAR(150) NOT NULL, Course NVARCHAR(50) NOT NULL, Type NVARCHAR(10) NOT NULL, YoutubeUrl NVARCHAR(500) NULL, OriginalFileName NVARCHAR(260) NULL, StoredFileName NVARCHAR(100) NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.Quizzes') IS NULL CREATE TABLE dbo.Quizzes (Id INT IDENTITY PRIMARY KEY, OwnerId INT NOT NULL REFERENCES dbo.Users(Id), Title NVARCHAR(150) NOT NULL, Description NVARCHAR(500) NULL, Course NVARCHAR(50) NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.QuizQuestions') IS NULL CREATE TABLE dbo.QuizQuestions (Id INT IDENTITY PRIMARY KEY, QuizId INT NOT NULL REFERENCES dbo.Quizzes(Id) ON DELETE CASCADE, Position INT NOT NULL, QuestionText NVARCHAR(500) NOT NULL, Type NVARCHAR(10) NOT NULL, AnswerKey NVARCHAR(200) NULL);
IF COL_LENGTH('dbo.QuizQuestions', 'Explanation') IS NULL ALTER TABLE dbo.QuizQuestions ADD Explanation NVARCHAR(1000) NULL;
IF OBJECT_ID('dbo.QuizChoices') IS NULL CREATE TABLE dbo.QuizChoices (Id INT IDENTITY PRIMARY KEY, QuestionId INT NOT NULL REFERENCES dbo.QuizQuestions(Id) ON DELETE CASCADE, ChoiceText NVARCHAR(200) NOT NULL, IsCorrect BIT NOT NULL DEFAULT 0);
IF OBJECT_ID('dbo.TeacherStudents', 'V') IS NULL EXEC('CREATE VIEW dbo.TeacherStudents AS SELECT Id, FullName, Age, ClassId, Difficulty FROM dbo.Students WHERE ClassId IS NOT NULL');
IF OBJECT_ID('dbo.ParentStudents', 'V') IS NULL EXEC('CREATE VIEW dbo.ParentStudents AS SELECT Id, FullName, Age, ParentId, Difficulty FROM dbo.Students WHERE ParentId IS NOT NULL');
IF OBJECT_ID('dbo.TeacherStudents', 'V') IS NOT NULL EXEC('ALTER VIEW dbo.TeacherStudents AS SELECT Id, FullName, Age, ClassId, Difficulty FROM dbo.Students WHERE ClassId IS NOT NULL');
IF OBJECT_ID('dbo.ParentStudents', 'V') IS NOT NULL EXEC('ALTER VIEW dbo.ParentStudents AS SELECT Id, FullName, Age, ParentId, Difficulty FROM dbo.Students WHERE ParentId IS NOT NULL');";
                    command.ExecuteNonQuery();
                }
            }

            EnsureAdminAccount();
        }

        public int Register(string fullName, string email, string password, string role)
        {
            var encodedPassword = HashPassword(password);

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
            const string sql = "SELECT Id, FullName, PasswordHash, Role, ProfileImageFileName FROM Users WHERE Email = @email AND IsActive = 1";
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@email", email.ToLowerInvariant());
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read() || !VerifyPassword(password, reader.GetString(2))) return null;
                    return new UserAccount
                    {
                        Id = reader.GetInt32(0),
                        FullName = reader.GetString(1),
                        Role = reader.GetString(3),
                        ProfileImageFileName = reader.IsDBNull(4) ? null : reader.GetString(4)
                    };
                }
            }
        }

        public void UpdateUserProfile(int userId, string fullName, string profileImageFileName)
        {
            const string sql = @"UPDATE Users
SET FullName = @name, ProfileImageFileName = COALESCE(@image, ProfileImageFileName)
WHERE Id = @id";
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@id", userId);
                command.Parameters.AddWithValue("@name", fullName);
                command.Parameters.Add("@image", System.Data.SqlDbType.NVarChar, 100).Value =
                    (object)profileImageFileName ?? DBNull.Value;
                connection.Open();
                if (command.ExecuteNonQuery() == 0) throw new InvalidOperationException("The account could not be found.");
            }
        }

        public List<AdminAccountViewModel> GetAdminAccounts()
        {
            var accounts = new List<AdminAccountViewModel>();
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand("SELECT Id, FullName, Email, Role, CreatedAt, IsActive FROM Users ORDER BY CreatedAt DESC", connection))
            {
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        accounts.Add(new AdminAccountViewModel
                        {
                            Id = reader.GetInt32(0),
                            FullName = reader.GetString(1),
                            Email = reader.GetString(2),
                            Role = reader.GetString(3),
                            CreatedAt = reader.GetDateTime(4),
                            IsActive = reader.GetBoolean(5)
                        });
                    }
                }
            }
            return accounts;
        }

        public List<AdminGenerationLogViewModel> GetAssessmentGenerationLogs(int limit = 100)
        {
            var logs = new List<AdminGenerationLogViewModel>();
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(@"SELECT TOP (@limit) l.JobId, u.FullName, u.Email, l.AssessmentTitle,
l.ModelName, l.Status, l.Progress, l.ErrorMessage, l.CreatedAt, l.CompletedAt
FROM AssessmentGenerationLogs l JOIN Users u ON u.Id = l.OwnerId ORDER BY l.CreatedAt DESC", connection))
            {
                command.Parameters.AddWithValue("@limit", limit);
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        logs.Add(new AdminGenerationLogViewModel
                        {
                            JobId = reader.GetString(0),
                            UserName = reader.GetString(1),
                            UserEmail = reader.GetString(2),
                            AssessmentTitle = reader.GetString(3),
                            ModelName = reader.GetString(4),
                            Status = reader.GetString(5),
                            Progress = reader.GetInt32(6),
                            ErrorMessage = reader.IsDBNull(7) ? null : reader.GetString(7),
                            CreatedAt = reader.GetDateTime(8),
                            CompletedAt = reader.IsDBNull(9) ? (DateTime?)null : reader.GetDateTime(9)
                        });
                    }
                }
            }
            return logs;
        }

        public void CreateAssessmentGenerationLog(string jobId, int ownerId, string title, string model)
        {
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(@"INSERT INTO AssessmentGenerationLogs
(JobId, OwnerId, AssessmentTitle, ModelName, Status, Progress)
VALUES (@job, @owner, @title, @model, 'queued', 15)", connection))
            {
                command.Parameters.AddWithValue("@job", jobId);
                command.Parameters.AddWithValue("@owner", ownerId);
                command.Parameters.AddWithValue("@title", title);
                command.Parameters.AddWithValue("@model", model);
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        public void UpdateAssessmentGenerationLog(string jobId, string status, int progress, string error)
        {
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(@"UPDATE AssessmentGenerationLogs SET Status = @status, Progress = @progress,
ErrorMessage = @error, CompletedAt = CASE WHEN @finished = 1 THEN SYSUTCDATETIME() ELSE CompletedAt END WHERE JobId = @job", connection))
            {
                var safeError = string.IsNullOrWhiteSpace(error) ? null : error.Substring(0, Math.Min(1000, error.Length));
                command.Parameters.AddWithValue("@job", jobId);
                command.Parameters.AddWithValue("@status", status);
                command.Parameters.AddWithValue("@progress", Math.Max(0, Math.Min(progress, 100)));
                command.Parameters.AddWithValue("@error", (object)safeError ?? DBNull.Value);
                command.Parameters.AddWithValue("@finished", status == "completed" || status == "failed");
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        public void SetAccountRole(int actingAdminId, int accountId, string role)
        {
            if (actingAdminId == accountId) throw new InvalidOperationException("You cannot change your own account role.");
            if (role != "Parent" && role != "Teacher") throw new InvalidOperationException("Choose a valid account role.");

            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand("UPDATE Users SET Role = @role WHERE Id = @id AND Role <> 'Admin'", connection))
            {
                command.Parameters.AddWithValue("@role", role);
                command.Parameters.AddWithValue("@id", accountId);
                connection.Open();
                if (command.ExecuteNonQuery() == 0)
                    throw new InvalidOperationException("The account was not found or administrator roles cannot be changed here.");
            }
        }

        public void SetAccountActive(int actingAdminId, int accountId, bool isActive)
        {
            if (actingAdminId == accountId) throw new InvalidOperationException("You cannot deactivate your own account.");

            using (var connection = new SqlConnection(connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    string role;
                    bool currentState;
                    using (var check = new SqlCommand("SELECT Role, IsActive FROM Users WITH (UPDLOCK, HOLDLOCK) WHERE Id = @id", connection, transaction))
                    {
                        check.Parameters.AddWithValue("@id", accountId);
                        using (var reader = check.ExecuteReader())
                        {
                            if (!reader.Read()) throw new InvalidOperationException("The account was not found.");
                            role = reader.GetString(0);
                            currentState = reader.GetBoolean(1);
                        }
                    }

                    if (!isActive && role == "Admin" && currentState)
                    {
                        using (var count = new SqlCommand("SELECT COUNT(*) FROM Users WITH (UPDLOCK, HOLDLOCK) WHERE Role = 'Admin' AND IsActive = 1", connection, transaction))
                        {
                            if ((int)count.ExecuteScalar() <= 1)
                                throw new InvalidOperationException("At least one active administrator account must remain.");
                        }
                    }

                    using (var update = new SqlCommand("UPDATE Users SET IsActive = @active WHERE Id = @id", connection, transaction))
                    {
                        update.Parameters.AddWithValue("@active", isActive);
                        update.Parameters.AddWithValue("@id", accountId);
                        update.ExecuteNonQuery();
                    }
                    transaction.Commit();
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

        public void AddMaterial(Material material)
        {
            const string sql = @"INSERT INTO Materials (OwnerId, Title, Course, Type, YoutubeUrl, OriginalFileName, StoredFileName, CreatedAt)
VALUES (@owner, @title, @course, @type, @youtube, @original, @stored, @created)";
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@owner", material.OwnerId);
                command.Parameters.AddWithValue("@title", material.Title);
                command.Parameters.AddWithValue("@course", NormalizeCourse(material.Course));
                command.Parameters.AddWithValue("@type", material.Type);
                command.Parameters.AddWithValue("@youtube", (object)material.YoutubeUrl ?? DBNull.Value);
                command.Parameters.AddWithValue("@original", (object)material.OriginalFileName ?? DBNull.Value);
                command.Parameters.AddWithValue("@stored", (object)material.StoredFileName ?? DBNull.Value);
                command.Parameters.AddWithValue("@created", material.CreatedAt);
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        public List<Material> GetMaterials(int ownerId, string course)
        {
            course = NormalizeCourse(course);
            var materials = new List<Material>();
            var sql = @"SELECT Id, OwnerId, Title, Course, Type, YoutubeUrl, OriginalFileName, StoredFileName, CreatedAt
FROM Materials WHERE OwnerId = @owner";
            var filter = !string.IsNullOrEmpty(course) && course != "All courses";
            if (filter)
                sql += string.Equals(course, "Counting", StringComparison.OrdinalIgnoreCase)
                    ? " AND (Course = @course OR Course = 'Numbers' OR Course = 'All courses')"
                    : " AND (Course = @course OR Course = 'All courses')";
            sql += " ORDER BY CreatedAt DESC";

            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@owner", ownerId);
                if (filter) command.Parameters.AddWithValue("@course", course);
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read()) materials.Add(ReadMaterial(reader));
                }
            }
            return materials;
        }

        public Material GetMaterial(int id, int ownerId)
        {
            const string sql = @"SELECT Id, OwnerId, Title, Course, Type, YoutubeUrl, OriginalFileName, StoredFileName, CreatedAt
FROM Materials WHERE Id = @id AND OwnerId = @owner";
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@id", id);
                command.Parameters.AddWithValue("@owner", ownerId);
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    return reader.Read() ? ReadMaterial(reader) : null;
                }
            }
        }

        // Returns the stored file name (if any) so the controller can delete the file from disk.
        public string DeleteMaterial(int id, int ownerId)
        {
            const string sql = "DELETE FROM Materials OUTPUT DELETED.StoredFileName WHERE Id = @id AND OwnerId = @owner";
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@id", id);
                command.Parameters.AddWithValue("@owner", ownerId);
                connection.Open();
                var result = command.ExecuteScalar();
                return result == null || result == DBNull.Value ? null : (string)result;
            }
        }

        private static Material ReadMaterial(SqlDataReader reader)
        {
            return new Material
            {
                Id = reader.GetInt32(0),
                OwnerId = reader.GetInt32(1),
                Title = reader.GetString(2),
                Course = NormalizeCourse(reader.GetString(3)),
                Type = reader.GetString(4),
                YoutubeUrl = reader.IsDBNull(5) ? null : reader.GetString(5),
                OriginalFileName = reader.IsDBNull(6) ? null : reader.GetString(6),
                StoredFileName = reader.IsDBNull(7) ? null : reader.GetString(7),
                CreatedAt = reader.GetDateTime(8)
            };
        }

        public int CreateQuiz(Quiz quiz)
        {
            const string sql = @"INSERT INTO Quizzes (OwnerId, Title, Description, Course)
OUTPUT INSERTED.Id VALUES (@owner, @title, @description, @course)";
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@owner", quiz.OwnerId);
                command.Parameters.AddWithValue("@title", quiz.Title);
                command.Parameters.AddWithValue("@description", (object)quiz.Description ?? DBNull.Value);
                command.Parameters.AddWithValue("@course", NormalizeCourse(quiz.Course));
                connection.Open();
                return (int)command.ExecuteScalar();
            }
        }

        public void UpdateQuiz(Quiz quiz)
        {
            const string sql = "UPDATE Quizzes SET Title = @title, Description = @description, Course = @course WHERE Id = @id AND OwnerId = @owner";
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@id", quiz.Id);
                command.Parameters.AddWithValue("@owner", quiz.OwnerId);
                command.Parameters.AddWithValue("@title", quiz.Title);
                command.Parameters.AddWithValue("@description", (object)quiz.Description ?? DBNull.Value);
                command.Parameters.AddWithValue("@course", NormalizeCourse(quiz.Course));
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        public List<Quiz> GetQuizzes(int ownerId, string course)
        {
            course = NormalizeCourse(course);
            var quizzes = new List<Quiz>();
            var sql = @"SELECT z.Id, z.OwnerId, z.Title, z.Description, z.Course, z.CreatedAt,
(SELECT COUNT(*) FROM QuizQuestions q WHERE q.QuizId = z.Id)
FROM Quizzes z WHERE z.OwnerId = @owner";
            var filter = !string.IsNullOrEmpty(course) && course != "All courses";
            if (filter)
                sql += string.Equals(course, "Counting", StringComparison.OrdinalIgnoreCase)
                    ? " AND (z.Course = @course OR z.Course = 'Numbers' OR z.Course = 'All courses')"
                    : " AND (z.Course = @course OR z.Course = 'All courses')";
            sql += " ORDER BY z.CreatedAt DESC";

            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@owner", ownerId);
                if (filter) command.Parameters.AddWithValue("@course", course);
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        quizzes.Add(new Quiz
                        {
                            Id = reader.GetInt32(0),
                            OwnerId = reader.GetInt32(1),
                            Title = reader.GetString(2),
                            Description = reader.IsDBNull(3) ? null : reader.GetString(3),
                            Course = NormalizeCourse(reader.GetString(4)),
                            CreatedAt = reader.GetDateTime(5),
                            QuestionCount = reader.GetInt32(6)
                        });
                    }
                }
            }
            return quizzes;
        }

        // Loads one quiz with its questions and choices. Returns null if it isn't this user's.
        public Quiz GetQuiz(int id, int ownerId)
        {
            using (var connection = new SqlConnection(connectionString))
            {
                connection.Open();
                Quiz quiz;

                using (var command = new SqlCommand("SELECT Id, OwnerId, Title, Description, Course, CreatedAt FROM Quizzes WHERE Id = @id AND OwnerId = @owner", connection))
                {
                    command.Parameters.AddWithValue("@id", id);
                    command.Parameters.AddWithValue("@owner", ownerId);
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        quiz = new Quiz
                        {
                            Id = reader.GetInt32(0),
                            OwnerId = reader.GetInt32(1),
                            Title = reader.GetString(2),
                            Description = reader.IsDBNull(3) ? null : reader.GetString(3),
                            Course = NormalizeCourse(reader.GetString(4)),
                            CreatedAt = reader.GetDateTime(5),
                            Questions = new List<QuizQuestion>()
                        };
                    }
                }

                using (var command = new SqlCommand("SELECT Id, Position, QuestionText, Type, AnswerKey, Explanation FROM QuizQuestions WHERE QuizId = @id ORDER BY Position, Id", connection))
                {
                    command.Parameters.AddWithValue("@id", id);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            quiz.Questions.Add(new QuizQuestion
                            {
                                Id = reader.GetInt32(0),
                                Position = reader.GetInt32(1),
                                QuestionText = reader.GetString(2),
                                Type = reader.GetString(3),
                                AnswerKey = reader.IsDBNull(4) ? null : reader.GetString(4),
                                Explanation = reader.IsDBNull(5) ? null : reader.GetString(5),
                                Choices = new List<QuizChoice>()
                            });
                        }
                    }
                }

                using (var command = new SqlCommand(@"SELECT c.Id, c.QuestionId, c.ChoiceText, c.IsCorrect
FROM QuizChoices c JOIN QuizQuestions q ON q.Id = c.QuestionId WHERE q.QuizId = @id ORDER BY c.Id", connection))
                {
                    command.Parameters.AddWithValue("@id", id);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var choice = new QuizChoice
                            {
                                Id = reader.GetInt32(0),
                                QuestionId = reader.GetInt32(1),
                                ChoiceText = reader.GetString(2),
                                IsCorrect = reader.GetBoolean(3)
                            };
                            var question = quiz.Questions.FirstOrDefault(q => q.Id == choice.QuestionId);
                            if (question != null) question.Choices.Add(choice);
                        }
                    }
                }

                return quiz;
            }
        }

        public bool AddQuestion(int quizId, int ownerId, QuizQuestion question)
        {
            using (var connection = new SqlConnection(connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    using (var check = new SqlCommand("SELECT COUNT(*) FROM Quizzes WHERE Id = @quiz AND OwnerId = @owner", connection, transaction))
                    {
                        check.Parameters.AddWithValue("@quiz", quizId);
                        check.Parameters.AddWithValue("@owner", ownerId);
                        if ((int)check.ExecuteScalar() == 0) return false;
                    }

                    int position;
                    using (var next = new SqlCommand("SELECT ISNULL(MAX(Position), 0) + 1 FROM QuizQuestions WHERE QuizId = @quiz", connection, transaction))
                    {
                        next.Parameters.AddWithValue("@quiz", quizId);
                        position = (int)next.ExecuteScalar();
                    }

                    int questionId;
                    using (var insert = new SqlCommand(@"INSERT INTO QuizQuestions (QuizId, Position, QuestionText, Type, AnswerKey, Explanation)
OUTPUT INSERTED.Id VALUES (@quiz, @position, @text, @type, @key, @explanation)", connection, transaction))
                    {
                        insert.Parameters.AddWithValue("@quiz", quizId);
                        insert.Parameters.AddWithValue("@position", position);
                        insert.Parameters.AddWithValue("@text", question.QuestionText);
                        insert.Parameters.AddWithValue("@type", question.Type);
                        insert.Parameters.AddWithValue("@key", (object)question.AnswerKey ?? DBNull.Value);
                        insert.Parameters.AddWithValue("@explanation", (object)question.Explanation ?? DBNull.Value);
                        questionId = (int)insert.ExecuteScalar();
                    }

                    foreach (var choice in question.Choices)
                    {
                        using (var insertChoice = new SqlCommand("INSERT INTO QuizChoices (QuestionId, ChoiceText, IsCorrect) VALUES (@question, @text, @correct)", connection, transaction))
                        {
                            insertChoice.Parameters.AddWithValue("@question", questionId);
                            insertChoice.Parameters.AddWithValue("@text", choice.ChoiceText);
                            insertChoice.Parameters.AddWithValue("@correct", choice.IsCorrect);
                            insertChoice.ExecuteNonQuery();
                        }
                    }

                    transaction.Commit();
                    return true;
                }
            }
        }

        public void DeleteQuestion(int questionId, int ownerId)
        {
            const string sql = @"DELETE q FROM QuizQuestions q JOIN Quizzes z ON z.Id = q.QuizId
WHERE q.Id = @id AND z.OwnerId = @owner";
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@id", questionId);
                command.Parameters.AddWithValue("@owner", ownerId);
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        public void DeleteQuiz(int id, int ownerId)
        {
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand("DELETE FROM Quizzes WHERE Id = @id AND OwnerId = @owner", connection))
            {
                command.Parameters.AddWithValue("@id", id);
                command.Parameters.AddWithValue("@owner", ownerId);
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        // Saves one score, then gives achievements: "Passed" at 75% and above, "Perfect score" at full marks.
        public void SaveQuizScore(int studentId, Quiz quiz, int score, int total)
        {
            using (var connection = new SqlConnection(connectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(@"INSERT INTO Assessments (StudentId, Name, Score, Total, TakenAt, QuizId)
VALUES (@student, @name, @score, @total, @taken, @quiz)", connection))
                {
                    command.Parameters.AddWithValue("@student", studentId);
                    command.Parameters.AddWithValue("@name", quiz.Title);
                    command.Parameters.AddWithValue("@score", score);
                    command.Parameters.AddWithValue("@total", total);
                    command.Parameters.AddWithValue("@taken", DateTime.Now);
                    command.Parameters.AddWithValue("@quiz", quiz.Id);
                    command.ExecuteNonQuery();
                }

                if (total > 0 && score * 100.0 / total >= 75)
                    AddAchievementOnce(connection, studentId, "Passed " + quiz.Title);
                if (total > 0 && score == total)
                    AddAchievementOnce(connection, studentId, "Perfect score in " + quiz.Title);
            }
        }

        private void AddAchievementOnce(SqlConnection connection, int studentId, string title)
        {
            const string sql = @"IF NOT EXISTS (SELECT 1 FROM Achievements WHERE StudentId = @student AND Title = @title)
INSERT INTO Achievements (StudentId, Title) VALUES (@student, @title)";
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@student", studentId);
                command.Parameters.AddWithValue("@title", title);
                command.ExecuteNonQuery();
            }
        }

        public List<QuizResult> GetQuizResults(int userId, string role)
        {
            const string sql = @"SELECT TOP 50 s.FullName, a.Name, a.Score, a.Total, a.TakenAt
FROM Assessments a JOIN Students s ON s.Id = a.StudentId
WHERE (@role = 'Parent' AND s.ParentId = @user)
   OR (@role = 'Teacher' AND s.ClassId IN (SELECT Id FROM Classes WHERE TeacherId = @user))
ORDER BY a.TakenAt DESC";
            var results = new List<QuizResult>();
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@user", userId);
                command.Parameters.AddWithValue("@role", role);
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        results.Add(new QuizResult
                        {
                            StudentName = reader.GetString(0),
                            Assessment = reader.GetString(1),
                            Score = reader.GetInt32(2),
                            Total = reader.GetInt32(3),
                            TakenAt = reader.GetDateTime(4)
                        });
                    }
                }
            }
            return results;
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

        private void EnsureAdminAccount()
        {
            var email = ReadEnvironmentSetting("ADMIN_EMAIL");
            var password = ReadEnvironmentSetting("ADMIN_PASSWORD");
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || password.Length < 12)
                return;

            SaveAdminAccount(email, password);
        }

        public void EnsureConfiguredAdminAccount(string loginEmail)
        {
            var email = ReadEnvironmentSetting("ADMIN_EMAIL");
            if (string.IsNullOrWhiteSpace(email) || !string.Equals(email.Trim(), (loginEmail ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                return;

            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand("SELECT COUNT(*) FROM Users WHERE Email = @email AND Role = 'Admin' AND IsActive = 1", connection))
            {
                command.Parameters.AddWithValue("@email", email.Trim().ToLowerInvariant());
                connection.Open();
                if ((int)command.ExecuteScalar() > 0) return;
            }

            var password = ReadEnvironmentSetting("ADMIN_PASSWORD");
            if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
                throw new InvalidOperationException("The configured admin password must be at least 12 characters. Update ADMIN_PASSWORD and try again.");

            SaveAdminAccount(email, password);
        }

        private void SaveAdminAccount(string email, string password)
        {
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(@"IF EXISTS (SELECT 1 FROM Users WHERE Email = @email)
    UPDATE Users SET FullName = CASE WHEN FullName = '' THEN 'Administrator' ELSE FullName END,
        PasswordHash = @password, Role = 'Admin', IsActive = 1 WHERE Email = @email
ELSE
    INSERT INTO Users (FullName, Email, PasswordHash, Role, IsActive)
    VALUES ('Administrator', @email, @password, 'Admin', 1)", connection))
            {
                command.Parameters.AddWithValue("@email", email.Trim().ToLowerInvariant());
                command.Parameters.AddWithValue("@password", HashPassword(password));
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        private static string ReadEnvironmentSetting(string name)
        {
            return Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User) ??
                Environment.GetEnvironmentVariable(name) ??
                Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine);
        }

        private static string HashPassword(string password)
        {
            var salt = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(salt);
            byte[] hash;
            using (var derive = new Rfc2898DeriveBytes(password, salt, 100000)) hash = derive.GetBytes(32);
            return Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(hash);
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
        public string ProfileImageFileName { get; set; }
    }

}
