using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;

namespace CampusEvents.Services;

public sealed class AdministratorBootstrapper
{
	private readonly UserManager<ApplicationUser> _userManager;

	public AdministratorBootstrapper(UserManager<ApplicationUser> userManager)
	{
		_userManager = userManager;
	}

	public async Task EnsureAdministratorAsync(
		string email,
		string password,
		string displayName)
	{
		var existingUser = await _userManager.FindByEmailAsync(email);
		if (existingUser is not null)
		{
			if (await _userManager.IsInRoleAsync(existingUser, RoleNames.Administrator))
			{
				return;
			}

			throw new InvalidOperationException(
				"The configured bootstrap email already belongs to a non-administrator account.");
		}

		var administrator = new ApplicationUser
		{
			UserName = email,
			Email = email,
			EmailConfirmed = true,
			DisplayName = displayName
		};
		var createResult = await _userManager.CreateAsync(administrator, password);
		if (!createResult.Succeeded)
		{
			throw new InvalidOperationException(
				$"Administrator bootstrap user creation failed: {FormatErrors(createResult)}");
		}

		var roleResult = await _userManager.AddToRoleAsync(
			administrator,
			RoleNames.Administrator);
		if (roleResult.Succeeded)
		{
			return;
		}

		var rollbackResult = await _userManager.DeleteAsync(administrator);
		var rollbackStatus = rollbackResult.Succeeded
			? "The new account was removed."
			: $"The account cleanup failed: {FormatErrors(rollbackResult)}";
		throw new InvalidOperationException(
			$"Administrator role assignment failed: {FormatErrors(roleResult)} {rollbackStatus}");
	}

	private static string FormatErrors(IdentityResult result) =>
		string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
}
