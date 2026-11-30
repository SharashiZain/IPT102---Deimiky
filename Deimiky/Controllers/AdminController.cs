using System.Web.Mvc;
using MathPlayground.Data;
using MathPlayground.Models;

namespace MathPlayground.Controllers
{
    public class AdminController : Controller
    {
        private readonly SchoolRepository repository = new SchoolRepository();
        private UserAccount CurrentUser { get { return Session["User"] as UserAccount; } }

        public ActionResult Dashboard()
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");
            if (user.Role != "Admin") return new HttpStatusCodeResult(403);

            ViewBag.CurrentAdminId = user.Id;
            return View(new AdminDashboardViewModel
            {
                Accounts = repository.GetAdminAccounts(),
                GenerationLogs = repository.GetAssessmentGenerationLogs()
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult SetRole(int accountId, string role)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");
            if (user.Role != "Admin") return new HttpStatusCodeResult(403);

            try
            {
                repository.SetAccountRole(user.Id, accountId, role);
                TempData["Success"] = "Account role updated.";
            }
            catch (System.InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("Dashboard");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult SetActive(int accountId, bool isActive)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Home");
            if (user.Role != "Admin") return new HttpStatusCodeResult(403);

            try
            {
                repository.SetAccountActive(user.Id, accountId, isActive);
                TempData["Success"] = isActive ? "Account activated." : "Account deactivated.";
            }
            catch (System.InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("Dashboard");
        }
    }
}
