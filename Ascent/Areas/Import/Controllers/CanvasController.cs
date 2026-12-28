using Ascent.Helpers;
using Ascent.Models;
using Ascent.Security;
using Ascent.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascent.Areas.Import.Controllers
{
    [Area("Import")]
    [Authorize(Policy = Constants.Policy.CanWrite)]
    public class CanvasController : Controller
    {
        private readonly PersonService _personService;
        private readonly ILogger<CanvasController> _logger;

        enum ImportResultType
        {
            Created = 0,
            Updated = 1,
            Unchanged = 2
        };

        public CanvasController(PersonService personService, ILogger<CanvasController> logger)
        {
            _personService = personService;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult ImportStudents()
        {
            return View();
        }

        [HttpPost]
        public IActionResult ImportStudents(IFormFile uploadedFile)
        {
            if (!CsvFile.TryRead(uploadedFile, ModelState, out var csvReader, "Student", "ID", "SIS User ID", "SIS Login ID"))
                return ImportStudents();

            int[] results = new int[3];
            while (csvReader.Next())
                results[(int)CreateOrUpdatePerson(csvReader)]++;

            return View("ImportStudentsResult", results);
        }

        private ImportResultType CreateOrUpdatePerson(ITableReader csvReader)
        {
            var result = ImportResultType.Unchanged;
            var cin = csvReader.Get("SIS User ID");
            var person = _personService.GetPersonByCampusId(cin);
            if (person == null)
            {
                result = ImportResultType.Created;
                var (firstName, lastName) = Utils.SplitName(csvReader.Get("Student"));
                person = new Person
                {
                    CampusId = cin,
                    FirstName = firstName,
                    LastName = lastName,
                    SchoolEmail = csvReader.Get("SIS Login ID"),
                    CanvasId = int.Parse(csvReader.Get("ID"))
                };
                _personService.AddPerson(person);
                _logger.LogInformation("New person [{cin}, {firstName} {lastName}] created during import.", cin, firstName, lastName);
            }
            else
            {
                if (person.CanvasId == null)
                {
                    person.CanvasId = int.Parse(csvReader.Get("ID"));
                    result = ImportResultType.Updated;
                }
                if (string.IsNullOrEmpty(person.SchoolEmail))
                {
                    person.SchoolEmail = csvReader.Get("SIS Login ID");
                    result = ImportResultType.Updated;
                }
                _personService.SaveChanges();
            }

            return result;
        }
    }
}
