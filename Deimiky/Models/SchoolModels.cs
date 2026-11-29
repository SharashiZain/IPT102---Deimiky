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
}
