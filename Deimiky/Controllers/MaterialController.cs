using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Mvc;
using MathPlayground.Assessment;
using MathPlayground.Data;

namespace MathPlayground.Controllers
{
    public class MaterialController : Controller
    {
        private readonly SchoolRepository repository = new SchoolRepository();
        private const int MaxFileBytes = 20 * 1024 * 1024;   // 20 MB

        private static readonly string[] Courses =
            { "Reading", "Counting", "Shapes", "Basic Calculation" };

        private UserAccount CurrentUser { get { return Session["User"] as UserAccount; } }

        private string UploadFolder
        {
            get
            {
                var path = Server.MapPath("~/App_Data/Materials");
                Directory.CreateDirectory(path);
                return path;
            }
        }

        // GET: /Material
        public ActionResult Index(string course)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            if (string.Equals(course, "Numbers", StringComparison.OrdinalIgnoreCase)) course = "Counting";
            ViewBag.SelectedCourse = string.IsNullOrEmpty(course) ? "All courses" : course;
            return View(repository.GetMaterials(user.Id, course));
        }

        // Shows the materials of one course. Used inside the Learning Hub.
        [ChildActionOnly]
        public ActionResult ForCourse(string course)
        {
            var user = CurrentUser;
            if (user == null) return new EmptyResult();

            ViewBag.CourseName = course;
            return PartialView("_CourseMaterials", repository.GetMaterials(user.Id, course));
        }

        // POST: /Material/Add
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Add(string title, string course, string type,
                                string youtubeUrl, HttpPostedFileBase pptFile, HttpPostedFileBase wordFile)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            if (string.IsNullOrWhiteSpace(title))
                return Fail("Please enter a title.");
            if (course != "All courses" && !Courses.Contains(course))
                return Fail("Please choose a valid course.");

            var material = new Material
            {
                OwnerId = user.Id,
                Title = title.Trim(),
                Course = course,
                Type = type,
                CreatedAt = DateTime.Now
            };

            if (type == "youtube")
            {
                Uri uri;
                if (!Uri.TryCreate(youtubeUrl, UriKind.Absolute, out uri) ||
                    !(uri.Host.EndsWith("youtube.com") || uri.Host == "youtu.be"))
                    return Fail("Please paste a valid YouTube link.");

                material.YoutubeUrl = uri.ToString();
            }
            else if (type == "ppt" || type == "word")
            {
                var file = type == "ppt" ? pptFile : wordFile;
                var allowed = type == "ppt" ? new[] { ".ppt", ".pptx" } : new[] { ".doc", ".docx" };

                if (file == null || file.ContentLength == 0)
                    return Fail("Please choose a file to upload.");
                if (file.ContentLength > MaxFileBytes)
                    return Fail("The file is too big (maximum 20 MB).");

                var ext = Path.GetExtension(file.FileName).ToLower();
                if (!allowed.Contains(ext))
                    return Fail("Wrong file type. Allowed: " + string.Join(", ", allowed));

                material.OriginalFileName = Path.GetFileName(file.FileName);
                material.StoredFileName = Guid.NewGuid().ToString("N") + ext;
                file.SaveAs(Path.Combine(UploadFolder, material.StoredFileName));
            }
            else
            {
                return Fail("Please choose a material type.");
            }

            repository.AddMaterial(material);

            TempData["Success"] = "Material added.";
            return RedirectToAction("Index");
        }

        // POST: /Material/Delete
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Delete(int id)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            var storedFileName = repository.DeleteMaterial(id, user.Id);
            if (!string.IsNullOrEmpty(storedFileName))
            {
                var path = Path.Combine(UploadFolder, storedFileName);
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }

            TempData["Success"] = "Material deleted.";
            return RedirectToAction("Index");
        }

        // GET: /Material/Open/5
        public ActionResult Open(int id, string returnCourse = null)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");

            var material = repository.GetMaterial(id, user.Id);
            if (material == null) return HttpNotFound();

            var model = new MaterialViewerViewModel
            {
                Title = material.Title,
                Type = material.Type,
                BackUrl = Courses.Contains(returnCourse) && returnCourse != "All courses"
                    ? Url.Action("Course", "Home", new { name = returnCourse })
                    : Url.Action("Index", "Material"),
                BackText = Courses.Contains(returnCourse) && returnCourse != "All courses"
                    ? "Back to " + returnCourse
                    : "Back to materials",
                Sections = new System.Collections.Generic.List<MaterialPreviewSection>()
            };

            if (material.Type == "youtube")
            {
                model.YoutubeEmbedUrl = YouTubeEmbedUrl(material.YoutubeUrl);
                if (model.YoutubeEmbedUrl == null)
                    model.Message = "This YouTube link could not be embedded. Please check the saved video URL.";
                return View("Viewer", model);
            }

            var extension = (Path.GetExtension(material.StoredFileName) ?? "").ToLowerInvariant();
            if (extension != ".docx" && extension != ".pptx")
            {
                model.Message = "In-site preview supports .docx and .pptx files. This legacy file must be saved as a modern Office document first.";
                return View("Viewer", model);
            }

            var path = Path.Combine(UploadFolder, material.StoredFileName);
            if (!System.IO.File.Exists(path)) return HttpNotFound();

            try
            {
                using (var stream = System.IO.File.OpenRead(path))
                    model.Sections = new DocumentTextReader().ReadSections(extension, stream);
                if (model.Sections.Count == 0)
                    model.Message = "No readable text was found in this document.";
            }
            catch (InvalidDataException exception)
            {
                model.Message = exception.Message;
            }
            catch
            {
                model.Message = "This document could not be previewed. Please check that it is a valid Office file.";
            }

            return View("Viewer", model);
        }

        private ActionResult Fail(string message)
        {
            TempData["Error"] = message;
            return RedirectToAction("Index");
        }

        private static string YouTubeEmbedUrl(string videoUrl)
        {
            Uri uri;
            if (!Uri.TryCreate(videoUrl, UriKind.Absolute, out uri)) return null;

            var host = uri.Host.ToLowerInvariant();
            var isYouTubeHost = host == "youtube.com" || host.EndsWith(".youtube.com") || host == "youtu.be";
            if (!isYouTubeHost) return null;

            string videoId = null;
            if (host == "youtu.be")
            {
                videoId = uri.AbsolutePath.Trim('/').Split('/').FirstOrDefault();
            }
            else
            {
                videoId = HttpUtility.ParseQueryString(uri.Query)["v"];
                if (string.IsNullOrWhiteSpace(videoId))
                {
                    var segments = uri.AbsolutePath.Trim('/').Split('/');
                    if (segments.Length >= 2 && (segments[0] == "embed" || segments[0] == "shorts" || segments[0] == "live"))
                        videoId = segments[1];
                }
            }

            return !string.IsNullOrWhiteSpace(videoId) && Regex.IsMatch(videoId, @"^[A-Za-z0-9_-]{11}$")
                ? "https://www.youtube-nocookie.com/embed/" + videoId + "?rel=0"
                : null;
        }
    }
}