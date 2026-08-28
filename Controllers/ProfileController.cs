using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SHMS.Web.Data;
using SHMS.Web.Models;
using SHMS.Web.ViewModels;

namespace SHMS.Web.Controllers;

[Authorize]
public class ProfileController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public ProfileController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager)
    {
        _db = db;
        _userManager = userManager;
        _signInManager = signInManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        return View(await BuildViewModelAsync(user));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            await PopulateReadOnlyAsync(model, user);
            return View(model);
        }

        var studentId = model.StudentId.Trim();

        
        var taken = await _db.Users
            .AnyAsync(u => u.Id != user.Id && u.StudentId != null && u.StudentId == studentId);

        if (taken)
        {
            ModelState.AddModelError(nameof(model.StudentId),
                "Another account already uses that student ID. Contact the hall office if this is wrong.");
            await PopulateReadOnlyAsync(model, user);
            return View(model);
        }

        user.FullName = model.FullName.Trim();
        user.StudentId = studentId;
        user.Department = model.Department.Trim();
        user.Semester = model.Semester;
        user.Year = model.Year ?? (model.Semester.HasValue
            ? (int)Math.Ceiling(model.Semester.Value / 2.0)
            : null);
        user.CGPA = model.CGPA;
        user.PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();
        user.HomeAddress = string.IsNullOrWhiteSpace(model.HomeAddress) ? null : model.HomeAddress.Trim();

        var wasComplete = user.ProfileCompleted;
        user.RefreshProfileCompletion();

        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            await PopulateReadOnlyAsync(model, user);
            return View(model);
        }

        TempData["Success"] = !wasComplete && user.ProfileCompleted
            ? "Profile complete — you can now apply for a room."
            : "Profile updated.";

        return RedirectToAction(nameof(Index));
    }


    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        
        await _signInManager.RefreshSignInAsync(user);

        TempData["Success"] = "Password changed.";
        return RedirectToAction(nameof(Index));
    }

    

    private async Task<ProfileViewModel> BuildViewModelAsync(ApplicationUser user)
    {
        var model = new ProfileViewModel
        {
            FullName = user.FullName,
            StudentId = user.StudentId ?? string.Empty,
            Department = user.Department ?? string.Empty,
            Semester = user.Semester,
            Year = user.Year,
            CGPA = user.CGPA,
            PhoneNumber = user.PhoneNumber,
            HomeAddress = user.HomeAddress
        };

        await PopulateReadOnlyAsync(model, user);
        return model;
    }

    private async Task PopulateReadOnlyAsync(ProfileViewModel model, ApplicationUser user)
    {
        model.Email = user.Email ?? string.Empty;
        model.ProfileCompleted = user.ProfileCompleted;

        model.CurrentAllocation = await _db.RoomAllocations
            .Include(a => a.Room)
                .ThenInclude(r => r!.Hall)
            .FirstOrDefaultAsync(a => a.StudentId == user.Id && a.IsActive);
    }
}
