using System;
using System.Collections.Generic;

namespace MathPlayground.Models
{
    public class DashboardStudent
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int? Age { get; set; }
        public string Difficulty { get; set; }
        public int AchievementCount { get; set; }
        public List<ScoreSummary> Scores { get; set; }
    }

    public class ScoreSummary
    {
        public string Assessment { get; set; }
        public int Score { get; set; }
        public int Total { get; set; }
    }

    public class TeacherDashboardViewModel
    {
        public string ClassName { get; set; }
        public List<DashboardStudent> Students { get; set; }
        public double AverageScore { get; set; }
        public int CertificateCount { get; set; }
    }

    public class ParentDashboardViewModel
    {
        public List<DashboardStudent> Children { get; set; }
        public double AverageScore { get; set; }
        public int AchievementCount { get; set; }
    }

    public class AdminAccountViewModel
    {
        public int Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Role { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsActive { get; set; }
    }

    public class AdminGenerationLogViewModel
    {
        public string JobId { get; set; }
        public string UserName { get; set; }
        public string UserEmail { get; set; }
        public string AssessmentTitle { get; set; }
        public string ModelName { get; set; }
        public string Status { get; set; }
        public int Progress { get; set; }
        public string ErrorMessage { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
    }

    public class AdminDashboardViewModel
    {
        public List<AdminAccountViewModel> Accounts { get; set; }
        public List<AdminGenerationLogViewModel> GenerationLogs { get; set; }
    }
}
