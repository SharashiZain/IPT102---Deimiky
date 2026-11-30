using MathPlayground.Models;
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Web;
using System.Web.Mvc;
using MathPlayground.Data;
using MathPlayground.Assessment;

namespace MathPlayground.Controllers
{
    public class QuizController : Controller
    {
        private readonly SchoolRepository repository = new SchoolRepository();

        private static readonly string[] Courses =
            { "Reading", "Numbers", "Counting", "Shapes", "Basic Calculation" };

        private UserAccount CurrentUser { get { return Session["User"] as UserAccount; } }

        private const int MaxAssessmentFileBytes = 5 * 1024 * 1024;
        private const string AssessmentDraftSessionKey = "GeneratedAssessmentDraft";

        // GET: /Quiz/Upload
        public ActionResult Upload()
        {
            if (CurrentUser == null) return RedirectToAction("Login", "Home");
            return View();
        }

        // POST: /Quiz/Generate
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Generate(HttpPostedFileBase lessonFile, string title, string course, string ageRange, int questionCount = 5)
        {
            var user = CurrentUser;
            if (user == null) return new HttpStatusCodeResult(401);

            if (lessonFile == null || lessonFile.ContentLength == 0)
                return Json(new { success = false, message = "Choose a Word or PowerPoint file." });
            if (lessonFile.ContentLength >= MaxAssessmentFileBytes)
                return Json(new { success = false, message = "The file must be smaller than 5 MB." });

            var extension = Path.GetExtension(lessonFile.FileName);
            if (!new[] { ".docx", ".pptx" }.Contains((extension ?? "").ToLowerInvariant()))
                return Json(new { success = false, message = "Only .docx and .pptx files are supported." });
            if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 150)
                return Json(new { success = false, message = "Enter an assessment title (up to 150 characters)." });
            if (course != "All courses" && !Courses.Contains(course))
                return Json(new { success = false, message = "Please choose a valid course." });
            if (ageRange != "3 to 4" && ageRange != "5 to 6" && ageRange != "7 to 8")
                return Json(new { success = false, message = "Please choose a valid age range." });
            if (questionCount < 1 || questionCount > 20)
                return Json(new { success = false, message = "Choose between 1 and 20 questions." });

            try
            {
                var text = new DocumentTextReader().Read(extension.ToLowerInvariant(), lessonFile.InputStream);
                if (string.IsNullOrWhiteSpace(text))
                    return Json(new { success = false, message = "The selected file does not contain readable text." });
                if (text.Length > 12000) text = text.Substring(0, 12000);

                var draft = new AssessmentDraft
                {
                    OwnerId = user.Id,
                    Title = title.Trim(),
                    Course = course,
                    AgeRange = ageRange,
                    Questions = new List<GeneratedQuizQuestion>()
                };
                var jobId = AssessmentGenerationQueue.Start(draft, text, questionCount);
                return Json(new { success = true, jobId });
            }
            catch (InvalidDataException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
            catch
            {
                return Json(new { success = false, message = "The document could not be read. Check the file and try again." });
            }
        }

        // GET: /Quiz/GenerationStatus?id=...
        [HttpGet]
        public ActionResult GenerationStatus(string id)
        {
            var user = CurrentUser;
            if (user == null) return new HttpStatusCodeResult(401);

            string state, message;
            int progress;
            AssessmentDraft draft;
            if (!AssessmentGenerationQueue.TryTakeStatus(id, user.Id, out state, out message, out progress, out draft))
                return Json(new { status = "notFound", message = "This generation request is no longer available.", progress = 0 }, JsonRequestBehavior.AllowGet);

            if (state == "completed") Session[AssessmentDraftSessionKey] = draft;
            return Json(new
            {
                status = state,
                message,
                progress,
                reviewUrl = state == "completed" ? Url.Action("ReviewGenerated", "Quiz") : null
            }, JsonRequestBehavior.AllowGet);
        }

        // GET: /Quiz/ReviewGenerated
        public ActionResult ReviewGenerated()
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            var draft = Session[AssessmentDraftSessionKey] as AssessmentDraft;
            if (draft == null || draft.OwnerId != user.Id) return RedirectToAction("Upload");
            return View(new ReviewAssessmentViewModel { Draft = draft, Questions = draft.Questions });
        }

        // POST: /Quiz/SaveGenerated
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult SaveGenerated(string title, string course, int[] selectedQuestions,
            string[] questionText, string[] choices, string[] correctAnswers, string[] explanations)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            var draft = Session[AssessmentDraftSessionKey] as AssessmentDraft;
            if (draft == null || draft.OwnerId != user.Id) return RedirectToAction("Upload");
            if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 150 ||
                (course != "All courses" && !Courses.Contains(course)))
            {
                TempData["Error"] = "Enter a valid title and course.";
                return RedirectToAction("ReviewGenerated");
            }

            var selected = (selectedQuestions ?? new int[0]).Distinct().Where(i => i >= 0 && i < draft.Questions.Count).ToList();
            if (selected.Count == 0)
            {
                TempData["Error"] = "Select at least one question to save.";
                return RedirectToAction("ReviewGenerated");
            }

            var quiz = new Quiz
            {
                OwnerId = user.Id,
                Title = title.Trim(),
                Description = "Generated from a lesson document for ages " + draft.AgeRange,
                Course = course
            };
            var quizId = repository.CreateQuiz(quiz);

            foreach (var index in selected)
            {
                var optionOffset = index * 4;
                if (questionText == null || index >= questionText.Length || choices == null ||
                    optionOffset + 3 >= choices.Length || correctAnswers == null || index >= correctAnswers.Length)
                    continue;

                var correct = (correctAnswers[index] ?? "").ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(questionText[index]) || !new[] { "A", "B", "C", "D" }.Contains(correct)) continue;
                var options = choices.Skip(optionOffset).Take(4).ToArray();
                if (options.Any(string.IsNullOrWhiteSpace)) continue;

                repository.AddQuestion(quizId, user.Id, new QuizQuestion
                {
                    QuestionText = questionText[index].Trim().Substring(0, Math.Min(500, questionText[index].Trim().Length)),
                    Type = "choice",
                    Explanation = explanations != null && index < explanations.Length
                        ? (explanations[index] ?? "").Trim().Substring(0, Math.Min(1000, (explanations[index] ?? "").Trim().Length)) : null,
                    Choices = options.Select((option, optionIndex) => new QuizChoice
                    {
                        ChoiceText = option.Trim().Substring(0, Math.Min(200, option.Trim().Length)),
                        IsCorrect = correct == ((char)('A' + optionIndex)).ToString()
                    }).ToList()
                });
            }

            var savedQuiz = repository.GetQuiz(quizId, user.Id);
            if (savedQuiz == null || savedQuiz.Questions.Count == 0)
            {
                repository.DeleteQuiz(quizId, user.Id);
                TempData["Error"] = "No valid questions were selected. Please review and try again.";
                return RedirectToAction("ReviewGenerated");
            }

            Session.Remove(AssessmentDraftSessionKey);
            TempData["Success"] = "Reviewed questions saved to your assessment.";
            return RedirectToAction("Edit", new { id = quizId });
        }

        // GET: /Quiz
        public ActionResult Index()
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");
            return View(repository.GetQuizzes(user.Id, null));
        }

        // POST: /Quiz/Create
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Create(string title, string description, string course)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            if (string.IsNullOrWhiteSpace(title))
            {
                TempData["Error"] = "Please enter a title.";
                return RedirectToAction("Index");
            }
            if (course != "All courses" && !Courses.Contains(course))
            {
                TempData["Error"] = "Please choose a valid course.";
                return RedirectToAction("Index");
            }

            var id = repository.CreateQuiz(new Quiz
            {
                OwnerId = user.Id,
                Title = title.Trim(),
                Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                Course = course
            });
            return RedirectToAction("Edit", new { id });
        }

        // GET: /Quiz/Edit/5  (the builder)
        public ActionResult Edit(int id)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            var quiz = repository.GetQuiz(id, user.Id);
            if (quiz == null) return HttpNotFound();
            return View(quiz);
        }

        // POST: /Quiz/SaveDetails/5
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult SaveDetails(int id, string title, string description, string course)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            if (string.IsNullOrWhiteSpace(title) || (course != "All courses" && !Courses.Contains(course)))
            {
                TempData["Error"] = "Please enter a title and choose a valid course.";
                return RedirectToAction("Edit", new { id });
            }

            repository.UpdateQuiz(new Quiz
            {
                Id = id,
                OwnerId = user.Id,
                Title = title.Trim(),
                Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                Course = course
            });
            TempData["Success"] = "Details saved.";
            return RedirectToAction("Edit", new { id });
        }

        // POST: /Quiz/AddQuestion/5
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult AddQuestion(int id, string questionText, string type,
                                        string[] choices, int? correct, string answerKey)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            // On any error, go back to the form with what the user typed
            Func<string, ActionResult> fail = message =>
                Fail(id, message, questionText, type, choices, correct, answerKey);

            if (string.IsNullOrWhiteSpace(questionText))
                return fail("Please type the question.");

            var question = new QuizQuestion
            {
                QuestionText = questionText.Trim(),
                Type = type,
                Choices = new List<QuizChoice>()
            };

            if (type == "choice")
            {
                if (choices == null || correct == null)
                    return fail("Please fill in the choices and pick the correct one.");

                for (int i = 0; i < choices.Length; i++)
                {
                    var text = (choices[i] ?? "").Trim();
                    if (text.Length == 0) continue;
                    question.Choices.Add(new QuizChoice { ChoiceText = text, IsCorrect = (i == correct.Value) });
                }

                if (question.Choices.Count < 2)
                    return fail("Add at least 2 choices.");
                if (!question.Choices.Any(c => c.IsCorrect))
                    return fail("The correct answer you picked has no text. Pick a filled-in choice.");
            }
            else if (type == "text")
            {
                question.AnswerKey = string.IsNullOrWhiteSpace(answerKey) ? null : answerKey.Trim();
            }
            else
            {
                return fail("Please choose a question type.");
            }

            if (!repository.AddQuestion(id, user.Id, question)) return HttpNotFound();

            TempData["Success"] = "Question added.";
            return RedirectToAction("Edit", new { id });
        }

        // POST: /Quiz/DeleteQuestion/5?questionId=12
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult DeleteQuestion(int id, int questionId)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            repository.DeleteQuestion(questionId, user.Id);
            return RedirectToAction("Edit", new { id });
        }

        // POST: /Quiz/Delete/5
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Delete(int id)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            repository.DeleteQuiz(id, user.Id);
            TempData["Success"] = "Assessment deleted.";
            return RedirectToAction("Index");
        }

        // GET: /Quiz/Present/5?q=1&reveal=false  (share-screen mode)
        public ActionResult Present(int id, int q = 1, bool reveal = false)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            var quiz = repository.GetQuiz(id, user.Id);
            if (quiz == null) return HttpNotFound();

            if (quiz.Questions.Count == 0)
            {
                TempData["Error"] = "Add at least one question first.";
                return RedirectToAction("Edit", new { id });
            }

            ViewBag.Number = System.Math.Max(1, System.Math.Min(q, quiz.Questions.Count));
            ViewBag.Reveal = reveal;
            return View(quiz);
        }

        private List<DashboardStudent> GetStudents(UserAccount user)
        {
            return user.Role == "Teacher"
                ? repository.GetTeacherDashboard(user.Id).Students
                : repository.GetParentDashboard(user.Id).Children;
        }

        // GET: /Quiz/Scores?ids=1&ids=2  (checklist, score sheet and recent results)
        public ActionResult Scores(int[] ids)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            var quizzes = repository.GetQuizzes(user.Id, null).Where(z => z.QuestionCount > 0).ToList();
            var selectedIds = (ids ?? new int[0]).Where(i => quizzes.Any(z => z.Id == i)).ToList();

            return View(new ScoresViewModel
            {
                Quizzes = quizzes,
                SelectedIds = selectedIds,
                Students = GetStudents(user),
                Results = repository.GetQuizResults(user.Id, user.Role)
            });
        }

        // POST: /Quiz/SaveScores
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult SaveScores(int[] ids)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            var selected = repository.GetQuizzes(user.Id, null)
                .Where(z => ids != null && ids.Contains(z.Id) && z.QuestionCount > 0).ToList();

            int saved = 0, skipped = 0;
            foreach (var student in GetStudents(user))        // only this user's own students
            {
                foreach (var quiz in selected)
                {
                    var raw = Request.Form["score_" + student.Id + "_" + quiz.Id];
                    if (string.IsNullOrWhiteSpace(raw)) continue;      // blank = not taken

                    int score;
                    if (!int.TryParse(raw, out score) || score < 0 || score > quiz.QuestionCount)
                    {
                        skipped++;
                        continue;
                    }

                    repository.SaveQuizScore(student.Id, quiz, score, quiz.QuestionCount);
                    saved++;
                }
            }

            if (skipped > 0)
                TempData["Error"] = skipped + " score(s) were skipped because they were not a number from 0 to the total.";
            if (saved > 0)
                TempData["Success"] = saved + " score(s) saved.";

            return RedirectToAction("Scores");
        }

        // Used inside the course pages
        [ChildActionOnly]
        public ActionResult ForCourse(string course)
        {
            var user = CurrentUser;
            if (user == null) return new EmptyResult();
            return PartialView("_CourseQuizzes", repository.GetQuizzes(user.Id, course));
        }
        private ActionResult Fail(int id, string message, string questionText = null, string type = null,
                          string[] choices = null, int? correct = null, string answerKey = null)
        {
            TempData["Error"] = message;
            TempData["DraftText"] = questionText;
            TempData["DraftType"] = type;
            TempData["DraftChoices"] = choices;
            TempData["DraftCorrect"] = correct;
            TempData["DraftKey"] = answerKey;
            return RedirectToAction("Edit", new { id });
        }
    }
}