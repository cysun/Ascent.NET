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
    public class GroupController : Controller
    {
        private readonly PersonService _personService;
        private readonly GroupService _groupService;

        public GroupController(PersonService personService, GroupService groupService)
        {
            _personService = personService;
            _groupService = groupService;
        }

        [HttpGet]
        public IActionResult Import()
        {
            return View(_groupService.GetRegularGroups());
        }

        [HttpPost]
        public IActionResult Import(int groupId, IFormFile uploadedFile)
        {
            if (!CsvFile.TryRead(uploadedFile, ModelState, out var csvReader, "CIN", "FirstName", "LastName"))
                return Import();

            while (csvReader.Next())
            {
                var person = GetOrCreatePerson(csvReader);
                _groupService.AddMemberToGroup(groupId, person.Id);
            }
            return RedirectToAction("View", "Group", new { Area = "", id = groupId });
        }

        private Person GetOrCreatePerson(ITableReader csvReader)
        {
            var cin = csvReader.Get("CIN");
            var person = _personService.GetPersonByCampusId(cin);
            if (person == null)
            {
                person = new Person
                {
                    CampusId = cin,
                    FirstName = csvReader.Get("FirstName"),
                    LastName = csvReader.Get("LastName")
                };
                _personService.AddPerson(person);
            }

            if (csvReader.HasColumn("Email"))
            {
                // There could be multiple emails 
                var emails = csvReader.Get("Email").Split(new string[] { ",", " " }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var email in emails)
                    person.UpdateEmail(email);
                _personService.SaveChanges();
            }

            return person;
        }
    }
}
