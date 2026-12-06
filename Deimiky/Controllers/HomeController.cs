using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Web;
using System.Web.Mvc;
using MathPlayground.Data;

// Keep the namespace line your project already has in this file.
namespace MathPlayground.Controllers
{
    public class HomeController : Controller
    {
        private readonly SchoolRepository repository = new SchoolRepository();
        public ActionResult Index() { return View(); }
        public ActionResult About() { return View(); }
        public ActionResult References() { return View(); }
        public ActionResult Numbers() { return RedirectToAction("Course", new { name = "Counting" }); }
        public ActionResult Shapes() { return View(); }
        public ActionResult Counting() { return RedirectToAction("Course", new { name = "Counting" }); }
        public ActionResult Operations() { return View(); }

        public ActionResult LearningHub() { return View(); }
        public ActionResult Reading() { return View(); }
        public ActionResult Assessments()
        {
            return RedirectToAction("Index", "Quiz");
        }
        public ActionResult Achievements() { return View(); }
        public ActionResult Certificate() { return View(); }

        public ActionResult Register()
        {
            var user = Session["User"] as UserAccount;
            if (user != null) return user.Role == "Admin"
                ? (ActionResult)RedirectToAction("Dashboard", "Admin")
                : RedirectToAction(user.Role == "Teacher" ? "TeacherDashboard" : "ParentDashboard");
            return View();
        }

        [HttpPost]
        public ActionResult Register(string fullName, string email, string password, string confirmPassword, string role)
        {
            if (Session["User"] != null) return RedirectToAction("Index");
            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || password != confirmPassword)
            {
                ModelState.AddModelError("", "Please complete all fields and make sure the passwords match.");
                return View();
            }

            try
            {
                repository.Register(fullName.Trim(), email.Trim(), password, role == "teacher" ? "Teacher" : "Parent");
                return RedirectToAction("Login");
            }
            catch (Exception exception)
            {
                ModelState.AddModelError("", exception.Message.IndexOf("UNIQUE", StringComparison.OrdinalIgnoreCase) >= 0 || exception.Message.IndexOf("duplicate", StringComparison.OrdinalIgnoreCase) >= 0 ? "That email is already registered." : "Registration could not be completed. Check that the database is running.");
                return View();
            }
        }

        public ActionResult AddStudent()
        {
            var user = Session["User"] as UserAccount;
            if (user == null) return RedirectToAction("Login");
            return View(user.Role == "Teacher" ? "~/Views/Home/Teacher/AddStudent.cshtml" : "~/Views/Home/Parent/AddChild.cshtml");
        }

        [HttpPost]
        public ActionResult AddStudent(string name, int? age)
        {
            var user = Session["User"] as UserAccount;
            if (user == null) return RedirectToAction("Login");
            if (string.IsNullOrWhiteSpace(name))
            {
                ModelState.AddModelError("", "Enter the student's name.");
                return View(user.Role == "Teacher" ? "~/Views/Home/Teacher/AddStudent.cshtml" : "~/Views/Home/Parent/AddChild.cshtml");
            }
            if (age.HasValue && (age.Value < 3 || age.Value > 9))
            {
                ModelState.AddModelError("age", "Age must be between 3 and 9.");
                return View(user.Role == "Teacher" ? "~/Views/Home/Teacher/AddStudent.cshtml" : "~/Views/Home/Parent/AddChild.cshtml");
            }
            repository.AddStudent(name.Trim(), age, user.Id, user.Role);
            return RedirectToAction(user.Role == "Teacher" ? "TeacherDashboard" : "ParentDashboard");
        }

        [HttpPost]
        public ActionResult UpdateStudent(int id, string name, int? age, string difficulty, bool returnToManage = false)
        {
            var user = Session["User"] as UserAccount;
            if (user == null) return RedirectToAction("Login");
            if (string.IsNullOrWhiteSpace(name)) return RedirectToAction(returnToManage ? (user.Role == "Teacher" ? "ManageClass" : "ManageChildren") : user.Role == "Teacher" ? "TeacherDashboard" : "ParentDashboard");
            if (age.HasValue && (age.Value < 3 || age.Value > 9)) return RedirectToAction(returnToManage ? (user.Role == "Teacher" ? "ManageClass" : "ManageChildren") : user.Role == "Teacher" ? "TeacherDashboard" : "ParentDashboard");
            repository.UpdateStudent(id, name.Trim(), age, difficulty ?? "Medium", user.Id, user.Role);
            return RedirectToAction(returnToManage ? (user.Role == "Teacher" ? "ManageClass" : "ManageChildren") : user.Role == "Teacher" ? "TeacherDashboard" : "ParentDashboard");
        }

        [HttpPost]
        public ActionResult DeleteStudent(int id, bool returnToManage = false)
        {
            var user = Session["User"] as UserAccount;
            if (user == null) return RedirectToAction("Login");
            repository.DeleteStudent(id, user.Id, user.Role);
            return RedirectToAction(returnToManage ? (user.Role == "Teacher" ? "ManageClass" : "ManageChildren") : user.Role == "Teacher" ? "TeacherDashboard" : "ParentDashboard");
        }

        public ActionResult Login()
        {
            var user = Session["User"] as UserAccount;
            if (user != null) return user.Role == "Admin"
                ? (ActionResult)RedirectToAction("Dashboard", "Admin")
                : RedirectToAction(user.Role == "Teacher" ? "TeacherDashboard" : "ParentDashboard");
            return View();
        }

        public ActionResult Profile()
        {
            var user = Session["User"] as UserAccount;
            if (user == null) return RedirectToAction("Login");
            return View(user);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult UpdateProfile(string fullName, HttpPostedFileBase profileImage)
        {
            var user = Session["User"] as UserAccount;
            if (user == null) return RedirectToAction("Login");

            fullName = (fullName ?? "").Trim();
            if (fullName.Length == 0 || fullName.Length > 120)
            {
                TempData["ProfileError"] = "Enter a name between 1 and 120 characters.";
                return RedirectToAction("Profile");
            }

            string newFileName = null;
            string newFilePath = null;
            if (profileImage != null && profileImage.ContentLength > 0)
            {
                var extension = Path.GetExtension(profileImage.FileName).ToLowerInvariant();
                if (profileImage.ContentLength > 4 * 1024 * 1024 ||
                    (extension != ".jpg" && extension != ".jpeg" && extension != ".png"))
                {
                    TempData["ProfileError"] = "Choose a JPG or PNG image smaller than 4 MB.";
                    return RedirectToAction("Profile");
                }

                var imageFolder = Server.MapPath("~/App_Data/ProfileImages");
                Directory.CreateDirectory(imageFolder);
                newFileName = Guid.NewGuid().ToString("N") + ".jpg";
                newFilePath = Path.Combine(imageFolder, newFileName);

                try
                {
                    using (var image = Image.FromStream(profileImage.InputStream, false, true))
                    {
                        if (image.Width > 4096 || image.Height > 4096)
                            throw new InvalidDataException();
                        using (var bitmap = new Bitmap(image)) bitmap.Save(newFilePath, ImageFormat.Jpeg);
                    }
                }
                catch
                {
                    TryDeleteProfileImage(newFileName);
                    TempData["ProfileError"] = "The selected file is not a valid image.";
                    return RedirectToAction("Profile");
                }
            }

            var oldFileName = user.ProfileImageFileName;
            try
            {
                repository.UpdateUserProfile(user.Id, fullName, newFileName);
                user.FullName = fullName;
                if (newFileName != null) user.ProfileImageFileName = newFileName;
                Session["User"] = user;
                TempData["ProfileSuccess"] = "Your profile settings were saved.";
            }
            catch
            {
                TryDeleteProfileImage(newFileName);
                TempData["ProfileError"] = "Your profile settings could not be saved. Please try again.";
                return RedirectToAction("Profile");
            }

            if (newFileName != null && !string.IsNullOrEmpty(oldFileName)) TryDeleteProfileImage(oldFileName);

            return RedirectToAction("Profile");
        }

        public ActionResult ProfileImage()
        {
            var user = Session["User"] as UserAccount;
            if (user == null || string.IsNullOrEmpty(user.ProfileImageFileName)) return HttpNotFound();

            var fileName = Path.GetFileName(user.ProfileImageFileName);
            var path = Server.MapPath("~/App_Data/ProfileImages/" + fileName);
            if (!System.IO.File.Exists(path)) return HttpNotFound();

            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();
            return File(path, "image/jpeg");
        }

        private void TryDeleteProfileImage(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return;
            var path = Path.Combine(Server.MapPath("~/App_Data/ProfileImages"), Path.GetFileName(fileName));
            try
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public ActionResult Course(string name)
        {
            var courseName = (name ?? "Reading").Trim();
            if (courseName.Equals("Numbers", StringComparison.OrdinalIgnoreCase)) courseName = "Counting";
            var viewName = courseName.Equals("Counting", StringComparison.OrdinalIgnoreCase) ? "Counting" :
                courseName.Equals("Shapes", StringComparison.OrdinalIgnoreCase) ? "Shapes" :
                courseName.Equals("Basic Calculation", StringComparison.OrdinalIgnoreCase) ? "Calculations" : "Reading";
            return View("~/Views/Home/Courses/" + viewName + ".cshtml", (object)courseName);
        }

        [HttpPost]
        public ActionResult Login(string email, string password)
        {
            if (Session["User"] != null) return RedirectToAction("Index");
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                ModelState.AddModelError("", "Enter your email and password.");
                return View();
            }
            try
            {
                repository.EnsureConfiguredAdminAccount(email.Trim());
                var user = repository.FindUser(email.Trim(), password);
                if (user == null)
                {
                    ModelState.AddModelError("", "The email or password is incorrect.");
                    return View();
                }
                Session["User"] = user;
                return user.Role == "Admin"
                    ? (ActionResult)RedirectToAction("Dashboard", "Admin")
                    : RedirectToAction(user.Role == "Teacher" ? "TeacherDashboard" : "ParentDashboard");
            }
            catch (InvalidOperationException exception)
            {
                ModelState.AddModelError("", exception.Message);
                return View();
            }
            catch (Exception)
            {
                ModelState.AddModelError("", "Login could not connect to the database. Make sure SQL Server LocalDB is running.");
                return View();
            }
        }

        public ActionResult Logout()
        {
            Session.Clear();
            return RedirectToAction("Index");
        }

        public ActionResult ParentDashboard()
        {
            var user = Session["User"] as UserAccount;
            if (user == null || user.Role != "Parent") return RedirectToAction("Login");
            return View("~/Views/Home/Parent/ParentDashboard.cshtml", repository.GetParentDashboard(user.Id));
        }

        public ActionResult TeacherDashboard()
        {
            var user = Session["User"] as UserAccount;
            if (user == null || user.Role != "Teacher") return RedirectToAction("Login");
            return View("~/Views/Home/Teacher/TeacherDashboard.cshtml", repository.GetTeacherDashboard(user.Id));
        }

        public ActionResult ManageClass()
        {
            var user = Session["User"] as UserAccount;
            if (user == null || user.Role != "Teacher") return RedirectToAction("Login");
            return View("~/Views/Home/Teacher/ManageClass.cshtml", repository.GetTeacherDashboard(user.Id));
        }

        public ActionResult ManageChildren()
        {
            var user = Session["User"] as UserAccount;
            if (user == null || user.Role != "Parent") return RedirectToAction("Login");
            return View("~/Views/Home/Parent/ManageChildren.cshtml", repository.GetParentDashboard(user.Id));
        }
        public ActionResult AddMaterial() { return RedirectToAction("Index", "Material"); }
    }
}