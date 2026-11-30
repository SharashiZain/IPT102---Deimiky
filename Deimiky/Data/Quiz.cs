using System;
using System.Collections.Generic;

namespace MathPlayground.Data
{
    public class Quiz
    {
        public int Id { get; set; }
        public int OwnerId { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Course { get; set; }
        public DateTime CreatedAt { get; set; }
        public int QuestionCount { get; set; }               // used by the list page
        public List<QuizQuestion> Questions { get; set; }    // filled by GetQuiz
    }

    public class QuizQuestion
    {
        public int Id { get; set; }
        public int Position { get; set; }
        public string QuestionText { get; set; }
        public string Type { get; set; }                     // "choice" or "text"
        public string AnswerKey { get; set; }                // short answer only
        public string Explanation { get; set; }
        public List<QuizChoice> Choices { get; set; }
    }

    public class QuizChoice
    {
        public int Id { get; set; }
        public int QuestionId { get; set; }
        public string ChoiceText { get; set; }
        public bool IsCorrect { get; set; }
    }
    public class QuizResult
    {
        public string StudentName { get; set; }
        public string Assessment { get; set; }
        public int Score { get; set; }
        public int Total { get; set; }
        public DateTime TakenAt { get; set; }
    }

    public class ScoresViewModel
    {
        public List<Quiz> Quizzes { get; set; }                                   // quizzes that have questions
        public List<int> SelectedIds { get; set; }                                // ticked in the checklist
        public List<MathPlayground.Models.DashboardStudent> Students { get; set; }
        public List<QuizResult> Results { get; set; }
    }
}