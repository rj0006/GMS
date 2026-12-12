using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Gms.Infrastructure.Auth;
using Gms.Models;

namespace Gms.Controllers;

// Sign-in, registration and error pages. Signed-in users go straight to the dashboard.
[AllowAnonymous]
public class HomeController : Controller
{
    public IActionResult Index() =>
        User.Identity?.IsAuthenticated == true ? LocalRedirect("~/Dashboard") : LocalRedirect("~/login");

    [HttpGet("/login")]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
            return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "~/Dashboard");
        ViewData["Title"] = "Sign in";
        ViewData["ReturnUrl"] = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
        return View();
    }

    [HttpGet("/register")]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return LocalRedirect("~/Dashboard");
        ViewData["Title"] = "Register your gym";
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}

public class AccountController : Controller
{
    public IActionResult AccessDenied()
    {
        ViewData["Title"] = "Access denied";
        return View();
    }
}

public class DashboardController : Controller
{
    [CheckPermission(Modules.Dashboard, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Dashboard";
        return View();
    }
}

public class MembersController : Controller
{
    [CheckPermission(Modules.Members, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Members";
        return View();
    }
}

public class StaffController : Controller
{
    [CheckPermission(Modules.Staff, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Staff";
        ViewData["Subtitle"] = "Trainers, front desk and other staff.";
        ViewData["Entity"] = "staff";
        ViewData["ModuleId"] = Modules.Staff;
        return View();
    }
}

public class LeadsController : Controller
{
    [CheckPermission(Modules.Leads, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Leads";
        return View();
    }
}

public class EquipmentController : Controller
{
    [CheckPermission(Modules.Equipment, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Equipment";
        ViewData["Subtitle"] = "What your gym has, and what is under repair.";
        ViewData["Entity"] = "equipment";
        ViewData["ModuleId"] = Modules.Equipment;
        return View();
    }
}

public class StaffAttendanceController : Controller
{
    [CheckPermission(Modules.StaffAttendance, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Staff Attendance";
        return View();
    }
}

public class StaffCheckInController : Controller
{
    public IActionResult Index(string? code)
    {
        ViewData["Title"] = "Staff check-in";
        ViewData["Code"] = code;
        return View();
    }
}

public class GymSetupController : Controller
{
    [CheckPermission(Modules.GymSetup, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Gym Setup";
        return View();
    }
}

public class PlansController : Controller
{
    [CheckPermission(Modules.Plans, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Plans";
        ViewData["Subtitle"] = "Membership plans and their prices.";
        ViewData["Entity"] = "plan";
        ViewData["ModuleId"] = Modules.Plans;
        return View();
    }
}

public class PaymentsController : Controller
{
    [CheckPermission(Modules.Payments, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Payments";
        return View();
    }
}

public class AttendanceController : Controller
{
    [CheckPermission(Modules.Attendance, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Attendance";
        return View();
    }
}

public class UsersController : Controller
{
    [CheckPermission(Modules.Users, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Users";
        return View();
    }
}

public class RolesController : Controller
{
    [CheckPermission(Modules.Roles, PermissionAction.View)]
    public IActionResult Index()
    {
        ViewData["Title"] = "Roles & Permissions";
        return View();
    }
}
