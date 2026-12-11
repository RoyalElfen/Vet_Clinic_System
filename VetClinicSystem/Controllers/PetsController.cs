using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.Models;
using VetClinicSystem.Services;
using VetClinicSystem.ViewModels;

namespace VetClinicSystem.Controllers;

[Authorize]
public class PetsController : Controller
{
    private static readonly string[] AllowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
    private const long MaxPhotoSizeBytes = 2 * 1024 * 1024;
    private const string PetUploadsUrlPrefix = "/uploads/pets/";

    private readonly IPetService _petService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _environment;

    public PetsController(
        IPetService petService,
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment environment)
    {
        _petService = petService;
        _userManager = userManager;
        _environment = environment;
    }

    [HttpGet]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Index()
    {
        var ownerId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var pets = await _petService.GetPetsByOwnerAsync(ownerId);
        return View(pets);
    }

    [HttpGet]
    [Authorize(Roles = "Customer,Veterinarian,Admin")]
    public async Task<IActionResult> Details(int id)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            return Challenge();
        }

        var isStaff = User.IsInRole("Admin") || User.IsInRole("Veterinarian");
        var pet = await _petService.GetPetByIdAsync(id);
        if (pet == null)
        {
            return NotFound();
        }

        if (!isStaff && pet.OwnerId != currentUserId)
        {
            return Forbid();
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
    [Authorize(Roles = "Customer")]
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
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PetFormViewModel model)
    {
        var ownerId = _userManager.GetUserId(User);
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
        if (model.PhotoFile != null && model.PhotoFile.Length > 0)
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

        var result = await _petService.AddPetAsync(ownerId, pet);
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
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Edit(int id)
    {
        var ownerId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var pet = await _petService.GetPetByIdAsync(id);
        if (pet == null)
        {
            return NotFound();
        }

        if (pet.OwnerId != ownerId)
        {
            return Forbid();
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
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PetFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var ownerId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var existingPet = await _petService.GetPetByIdAsync(id);
        if (existingPet == null)
        {
            return NotFound();
        }

        if (existingPet.OwnerId != ownerId)
        {
            return Forbid();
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

        if (model.PhotoFile != null && model.PhotoFile.Length > 0)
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

        var result = await _petService.UpdatePetAsync(ownerId, pet);
        if (!result.Success)
        {
            DeleteUploadedPhotoIfExists(newlyUploadedPhotoUrl);
            TempData["Error"] = result.Message;
            return View(model);
        }

        if (newlyUploadedPhotoUrl != null && !string.Equals(existingPet.PhotoUrl, newlyUploadedPhotoUrl, StringComparison.OrdinalIgnoreCase))
        {
            DeleteUploadedPhotoIfExists(existingPet.PhotoUrl);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [HttpPost]
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var ownerId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var existingPet = await _petService.GetPetByIdAsync(id);
        if (existingPet == null)
        {
            return NotFound();
        }

        if (existingPet.OwnerId != ownerId)
        {
            return Forbid();
        }

        var result = await _petService.DeletePetAsync(id, ownerId);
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
    [Authorize(Roles = "Customer,Veterinarian,Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddVaccination(
        [Bind(Prefix = "NewVaccination")] VaccinationCreateViewModel model)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            return Challenge();
        }

        var isStaff = User.IsInRole("Admin") || User.IsInRole("Veterinarian");
        var pet = await _petService.GetPetByIdAsync(model.PetId);
        if (pet == null)
        {
            return NotFound();
        }

        if (!isStaff && pet.OwnerId != currentUserId)
        {
            return Forbid();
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

        var ownerCheckId = isStaff ? null : currentUserId;
        var result = await _petService.AddVaccinationRecordAsync(record, ownerCheckId);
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

    [HttpGet]
    [Authorize(Roles = "Customer,Veterinarian,Admin")]
    public async Task<IActionResult> EditVaccination(int id)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            return Challenge();
        }

        var isStaff = User.IsInRole("Admin") || User.IsInRole("Veterinarian");
        var existingRecord = await _petService.GetVaccinationRecordByIdAsync(id);
        if (existingRecord == null || existingRecord.Pet == null)
        {
            return NotFound();
        }

        if (!isStaff && existingRecord.Pet.OwnerId != currentUserId)
        {
            return Forbid();
        }

        var model = new VaccinationEditViewModel
        {
            Id = existingRecord.Id,
            PetId = existingRecord.PetId,
            PetName = existingRecord.Pet.Name,
            VaccineName = existingRecord.VaccineName,
            AdministeredDate = existingRecord.AdministeredDate,
            NextDoseDate = existingRecord.NextDoseDate,
            Notes = existingRecord.Notes
        };

        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = "Customer,Veterinarian,Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditVaccination(int id, VaccinationEditViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            return Challenge();
        }

        var isStaff = User.IsInRole("Admin") || User.IsInRole("Veterinarian");
        var existingRecord = await _petService.GetVaccinationRecordByIdAsync(id);
        if (existingRecord == null || existingRecord.Pet == null)
        {
            return NotFound();
        }

        if (!isStaff && existingRecord.Pet.OwnerId != currentUserId)
        {
            return Forbid();
        }

        model.PetId = existingRecord.PetId;
        model.PetName = existingRecord.Pet.Name;

        if (model.NextDoseDate.HasValue && model.NextDoseDate.Value < model.AdministeredDate)
        {
            ModelState.AddModelError(
                nameof(model.NextDoseDate),
                "Sonraki doz tarihi uygulama tarihinden önce olamaz.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var updatedRecord = new VaccinationRecord
        {
            Id = model.Id,
            PetId = existingRecord.PetId,
            VaccineName = model.VaccineName,
            AdministeredDate = model.AdministeredDate,
            NextDoseDate = model.NextDoseDate,
            Notes = model.Notes
        };

        var ownerCheckId = isStaff ? null : currentUserId;
        var result = await _petService.UpdateVaccinationRecordAsync(updatedRecord, ownerCheckId);
        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = existingRecord.PetId });
    }

    [HttpPost]
    [Authorize(Roles = "Customer,Veterinarian,Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteVaccination(int recordId, int petId)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            return Challenge();
        }

        var isStaff = User.IsInRole("Admin") || User.IsInRole("Veterinarian");
        var existingRecord = await _petService.GetVaccinationRecordByIdAsync(recordId);
        if (existingRecord == null || existingRecord.Pet == null || existingRecord.PetId != petId)
        {
            return NotFound();
        }

        if (!isStaff && existingRecord.Pet.OwnerId != currentUserId)
        {
            return Forbid();
        }

        var ownerCheckId = isStaff ? null : currentUserId;
        var result = await _petService.DeleteVaccinationRecordAsync(recordId, ownerCheckId);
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
        if (photoFile == null || photoFile.Length == 0)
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
        var uploadsDir = Path.Combine(_environment.WebRootPath, "uploads", "pets");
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

        var fullPath = Path.Combine(_environment.WebRootPath, "uploads", "pets", fileName);
        if (System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
        }
    }
}
