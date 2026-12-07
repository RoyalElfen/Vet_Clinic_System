using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.Models;
using VetClinicSystem.Services;
using VetClinicSystem.ViewModels;

namespace VetClinicSystem.Controllers;

[Authorize(Roles = "Customer")]
public class PetsController(
    IPetService petService,
    UserManager<ApplicationUser> userManager,
    IWebHostEnvironment environment) : Controller
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];
    private const long MaxPhotoSizeBytes = 2 * 1024 * 1024;
    private const string PetUploadsUrlPrefix = "/uploads/pets/";

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var ownerId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var pets = await petService.GetPetsByOwnerAsync(ownerId);
        return View(pets);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var ownerId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var pet = await petService.GetPetByIdAsync(id, ownerId);
        if (pet is null)
        {
            return NotFound();
        }

        var viewModel = new PetDetailsViewModel
        {
            Pet = pet,
            NewVaccination = new VaccinationCreateViewModel
            {
                PetId = pet.Id,
                AdministeredDate = DateOnly.FromDateTime(DateTime.Today)
            }
        };

        return View(viewModel);
    }

    [HttpGet]
    public IActionResult Create()
    {
        var model = new PetFormViewModel
        {
            BirthDate = DateOnly.FromDateTime(DateTime.Today.AddYears(-1)),
            WeightKg = 1.0
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PetFormViewModel model)
    {
        var ownerId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        if (model.BirthDate > DateOnly.FromDateTime(DateTime.Today))
        {
            ModelState.AddModelError(nameof(model.BirthDate), "Doğum tarihi bugünden ileri bir tarih olamaz.");
        }

        ValidatePhotoFile(model.PhotoFile);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        string? uploadedPhotoUrl = null;
        if (model.PhotoFile is { Length: > 0 })
        {
            uploadedPhotoUrl = await SavePhotoAsync(model.PhotoFile);
        }

        var pet = new Pet
        {
            Name = model.Name,
            Species = model.Species,
            Breed = model.Breed,
            BirthDate = model.BirthDate,
            WeightKg = model.WeightKg,
            PhotoUrl = uploadedPhotoUrl
        };

        var result = await petService.AddPetAsync(ownerId, pet);
        if (!result.Success)
        {
            DeleteUploadedPhotoIfExists(uploadedPhotoUrl);
            TempData["Error"] = result.Message;
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var ownerId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var pet = await petService.GetPetByIdAsync(id, ownerId);
        if (pet is null)
        {
            return NotFound();
        }

        var model = new PetFormViewModel
        {
            Id = pet.Id,
            Name = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            BirthDate = pet.BirthDate,
            WeightKg = pet.WeightKg,
            ExistingPhotoUrl = pet.PhotoUrl
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PetFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var ownerId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var existingPet = await petService.GetPetByIdAsync(id, ownerId);
        if (existingPet is null)
        {
            return NotFound();
        }

        model.ExistingPhotoUrl = existingPet.PhotoUrl;

        if (model.BirthDate > DateOnly.FromDateTime(DateTime.Today))
        {
            ModelState.AddModelError(nameof(model.BirthDate), "Doğum tarihi bugünden ileri bir tarih olamaz.");
        }

        ValidatePhotoFile(model.PhotoFile);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        string? newlyUploadedPhotoUrl = null;
        var finalPhotoUrl = existingPet.PhotoUrl;

        if (model.PhotoFile is { Length: > 0 })
        {
            newlyUploadedPhotoUrl = await SavePhotoAsync(model.PhotoFile);
            finalPhotoUrl = newlyUploadedPhotoUrl;
        }

        var pet = new Pet
        {
            Id = model.Id,
            Name = model.Name,
            Species = model.Species,
            Breed = model.Breed,
            BirthDate = model.BirthDate,
            WeightKg = model.WeightKg,
            PhotoUrl = finalPhotoUrl
        };

        var result = await petService.UpdatePetAsync(ownerId, pet);
        if (!result.Success)
        {
            DeleteUploadedPhotoIfExists(newlyUploadedPhotoUrl);
            TempData["Error"] = result.Message;
            return View(model);
        }

        if (newlyUploadedPhotoUrl is not null && !string.Equals(existingPet.PhotoUrl, newlyUploadedPhotoUrl, StringComparison.OrdinalIgnoreCase))
        {
            DeleteUploadedPhotoIfExists(existingPet.PhotoUrl);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var ownerId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var existingPet = await petService.GetPetByIdAsync(id, ownerId);
        if (existingPet is null)
        {
            return NotFound();
        }

        var result = await petService.DeletePetAsync(id, ownerId);
        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            return RedirectToAction(nameof(Details), new { id });
        }

        DeleteUploadedPhotoIfExists(existingPet.PhotoUrl);
        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddVaccination(
        [Bind(Prefix = "NewVaccination")] VaccinationCreateViewModel model)
    {
        var ownerId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var pet = await petService.GetPetByIdAsync(model.PetId, ownerId);
        if (pet is null)
        {
            return NotFound();
        }

        if (model.NextDoseDate.HasValue && model.NextDoseDate.Value < model.AdministeredDate)
        {
            ModelState.AddModelError(
                "NewVaccination.NextDoseDate",
                "Sonraki doz tarihi uygulama tarihinden önce olamaz.");
        }

        if (!ModelState.IsValid)
        {
            var viewModel = new PetDetailsViewModel
            {
                Pet = pet,
                NewVaccination = model
            };

            return View(nameof(Details), viewModel);
        }

        var record = new VaccinationRecord
        {
            PetId = model.PetId,
            VaccineName = model.VaccineName,
            AdministeredDate = model.AdministeredDate,
            NextDoseDate = model.NextDoseDate,
            Notes = model.Notes
        };

        var result = await petService.AddVaccinationRecordAsync(record, ownerId);
        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            var viewModel = new PetDetailsViewModel
            {
                Pet = pet,
                NewVaccination = model
            };

            return View(nameof(Details), viewModel);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = model.PetId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteVaccination(int recordId, int petId)
    {
        var ownerId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var pet = await petService.GetPetByIdAsync(petId, ownerId);
        if (pet is null || !pet.VaccinationRecords.Any(v => v.Id == recordId))
        {
            return NotFound();
        }

        var result = await petService.DeleteVaccinationRecordAsync(recordId, ownerId);
        if (!result.Success)
        {
            TempData["Error"] = result.Message;
        }
        else
        {
            TempData["Success"] = result.Message;
        }

        return RedirectToAction(nameof(Details), new { id = petId });
    }

    private void ValidatePhotoFile(IFormFile? photoFile)
    {
        if (photoFile is null || photoFile.Length == 0)
        {
            return;
        }

        var extension = Path.GetExtension(photoFile.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            ModelState.AddModelError(
                nameof(PetFormViewModel.PhotoFile),
                "Yalnızca .jpg, .jpeg, .png ve .webp uzantılı görseller yüklenebilir.");
        }

        if (photoFile.Length > MaxPhotoSizeBytes)
        {
            ModelState.AddModelError(
                nameof(PetFormViewModel.PhotoFile),
                "Fotoğraf boyutu en fazla 2 MB olabilir.");
        }
    }

    private async Task<string> SavePhotoAsync(IFormFile photoFile)
    {
        var uploadsDir = Path.Combine(environment.WebRootPath, "uploads", "pets");
        Directory.CreateDirectory(uploadsDir);

        var extension = Path.GetExtension(photoFile.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(uploadsDir, fileName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await photoFile.CopyToAsync(stream);

        return $"{PetUploadsUrlPrefix}{fileName}";
    }

    private void DeleteUploadedPhotoIfExists(string? photoUrl)
    {
        if (string.IsNullOrWhiteSpace(photoUrl) ||
            !photoUrl.StartsWith(PetUploadsUrlPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var fileName = Path.GetFileName(photoUrl);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return;
        }

        var fullPath = Path.Combine(environment.WebRootPath, "uploads", "pets", fileName);
        if (System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
        }
    }
}
