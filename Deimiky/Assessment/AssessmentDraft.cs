using System.Collections.Generic;
using MathPlayground.Data;

namespace MathPlayground.Assessment
{
    public class AssessmentDraft
    {
        public int OwnerId { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Course { get; set; }
        public string AgeRange { get; set; }
        public List<GeneratedQuizQuestion> Questions { get; set; }
    }

    public class GeneratedQuizQuestion
    {
        public string QuestionText { get; set; }
        public List<string> Options { get; set; }
        public string CorrectAnswer { get; set; }
        public string Explanation { get; set; }
    }

    public class ReviewAssessmentViewModel
    {
        public AssessmentDraft Draft { get; set; }
        public List<GeneratedQuizQuestion> Questions { get; set; }
    }
}
    