using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using CampusEvents.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Controllers;

[Authorize(Roles = RoleNames.Administrator)]
public class AdminCategoriesController : Controller
{
	private readonly ApplicationDbContext _context;

	public AdminCategoriesController(ApplicationDbContext context)
	{
		_context = context;
	}

	[HttpGet]
	public async Task<IActionResult> Index()
	{
		var categories = await _context.Categories.AsNoTracking()
			.OrderBy(category => category.Name)
			.ToListAsync();
		return View(categories);
	}

	[HttpGet]
	public IActionResult Create() => View(new CategoryInputModel());

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Create(CategoryInputModel model)
	{
		await ValidateUniqueNameAsync(model);
		if (!ModelState.IsValid) return View(model);

		var category = new Category { Name = model.Name.Trim() };
		_context.Categories.Add(category);
		try
		{
			await _context.SaveChangesAsync();
		}
		catch (DbUpdateException)
		{
			_context.Entry(category).State = EntityState.Detached;
			ModelState.AddModelError(nameof(CategoryInputModel.Name), "A Category with this name already exists.");
			return View(model);
		}

		TempData["StatusMessage"] = $"{category.Name} was created.";
		return RedirectToAction(nameof(Index));
	}

	[HttpGet]
	public async Task<IActionResult> Edit(int id)
	{
		var category = await _context.Categories.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
		if (category is null) return NotFound();
		return View(new CategoryInputModel { Name = category.Name });
	}

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Edit(int id, CategoryInputModel model)
	{
		var category = await _context.Categories.FirstOrDefaultAsync(item => item.Id == id);
		if (category is null) return NotFound();

		await ValidateUniqueNameAsync(model, id);
		if (!ModelState.IsValid) return View(model);

		category.Name = model.Name.Trim();
		try
		{
			await _context.SaveChangesAsync();
		}
		catch (DbUpdateException)
		{
			ModelState.AddModelError(nameof(CategoryInputModel.Name), "A Category with this name already exists.");
			return View(model);
		}

		TempData["StatusMessage"] = $"{category.Name} was updated.";
		return RedirectToAction(nameof(Index));
	}

	[HttpGet]
	public async Task<IActionResult> Delete(int id)
	{
		var category = await _context.Categories.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
		if (category is null) return NotFound();
		ViewBag.IsInUse = await _context.Events.AnyAsync(item => item.CategoryId == id);
		return View(category);
	}

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> DeleteConfirmed(int id)
	{
		var category = await _context.Categories.FirstOrDefaultAsync(item => item.Id == id);
		if (category is null) return NotFound();
		if (await _context.Events.AnyAsync(item => item.CategoryId == id))
		{
			TempData["ErrorMessage"] = "This Category cannot be deleted while Events reference it.";
			return RedirectToAction(nameof(Index));
		}

		_context.Categories.Remove(category);
		await _context.SaveChangesAsync();
		TempData["StatusMessage"] = $"{category.Name} was deleted.";
		return RedirectToAction(nameof(Index));
	}

	private async Task ValidateUniqueNameAsync(CategoryInputModel model, int? excludedId = null)
	{
		if (string.IsNullOrWhiteSpace(model.Name)) return;
		var candidate = model.Name.Trim();
		var exists = await _context.Categories.AsNoTracking().AnyAsync(category =>
			(!excludedId.HasValue || category.Id != excludedId.Value) &&
			category.Name.ToUpper() == candidate.ToUpper());
		if (exists)
		{
			ModelState.AddModelError(nameof(CategoryInputModel.Name), "A Category with this name already exists.");
		}
	}
}
