using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Website.Data;
using Website.Models.Identity;
using Website.Models.ViewModels;
using Website.Services.Interfaces;

namespace Website.Controllers;

[Authorize(Roles = "SuperAdmin")]
public class UsersController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IActivityLogService _activityLogService;

    public UsersController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, IActivityLogService activityLogService)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _activityLogService = activityLogService;
    }

    public IActionResult Index()
    {
        var users = _userManager.Users.ToList();
        return View(users);
    }

    public IActionResult Create()
    {
        ViewBag.Roles = _roleManager.Roles.Select(r => r.Name!).ToList();
        return View(new CreateUserViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Roles = _roleManager.Roles.Select(r => r.Name!).ToList();
            return View(model);
        }

        var user = new ApplicationUser
        {
            FullName = model.FullName,
            Email = model.Email,
            UserName = model.Email,
            EmailConfirmed = true
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            ViewBag.Roles = _roleManager.Roles.Select(r => r.Name!).ToList();
            return View(model);
        }

        if (await _roleManager.RoleExistsAsync(model.Role))
        {
            await _userManager.AddToRoleAsync(user, model.Role);
        }

        await _activityLogService.LogAsync("UserCreated", nameof(ApplicationUser), user.Id, $"User '{user.Email}' created with role '{model.Role}'");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var roles = await _userManager.GetRolesAsync(user);
        var vm = new EditUserViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Role = roles.FirstOrDefault() ?? DbSeeder.UserRole,
            LockAccount = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow
        };

        ViewBag.Roles = _roleManager.Roles.Select(r => r.Name!).ToList();
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditUserViewModel model)
    {
        var user = await _userManager.FindByIdAsync(model.Id);
        if (user is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Roles = _roleManager.Roles.Select(r => r.Name!).ToList();
            return View(model);
        }

        user.FullName = model.FullName;
        user.Email = model.Email;
        user.UserName = model.Email;
        user.LockoutEnabled = true;
        user.LockoutEnd = model.LockAccount ? DateTimeOffset.UtcNow.AddYears(50) : null;
        user.IsLockedManually = model.LockAccount;

        await _userManager.UpdateAsync(user);

        var existingRoles = await _userManager.GetRolesAsync(user);
        if (existingRoles.Any())
        {
            await _userManager.RemoveFromRolesAsync(user, existingRoles);
        }

        if (await _roleManager.RoleExistsAsync(model.Role))
        {
            await _userManager.AddToRoleAsync(user, model.Role);
        }

        await _activityLogService.LogAsync("UserUpdated", nameof(ApplicationUser), user.Id, $"User '{user.Email}' updated");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        return View(new ResetPasswordViewModel { UserId = user.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByIdAsync(model.UserId);
        if (user is null)
        {
            return NotFound();
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        await _activityLogService.LogAsync("UserPasswordReset", nameof(ApplicationUser), user.Id, $"Password reset for '{user.Email}'");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var email = user.Email ?? user.UserName ?? user.Id;
        await _userManager.DeleteAsync(user);
        await _activityLogService.LogAsync("UserDeleted", nameof(ApplicationUser), id, $"User '{email}' deleted");
        return RedirectToAction(nameof(Index));
    }
}
