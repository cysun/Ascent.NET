using System.ComponentModel.DataAnnotations;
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
    public class RubricDataController : Controller
    {
        private readonly PersonService _personService;
        private readonly RubricService _rubricService;
        private readonly RubricDataService _rubricDataService;
        private readonly ILogger<RubricDataController> _logger;

        public RubricDataController(PersonService personService, RubricService rubricService,
            RubricDataService rubricDataService, ILogger<RubricDataController> logger)
        {
            _personService = personService;
            _rubricService = rubricService;
            _rubricDataService = rubricDataService;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Import() => ImportForm(new RubricDataImportInputModel());

        private IActionResult ImportForm(RubricDataImportInputModel input)
        {
            ViewBag.Rubrics = _rubricService.GetRubrics();
            return View(input);
        }

        [HttpPost]
        public IActionResult Import(RubricDataImportInputModel input, IFormFile uploadedFile)
        {
            if (!ModelState.IsValid) return ImportForm(input);

            var term = new Term(input.TermCode);
            var criteria = _rubricService.GetCriteria(input.RubricId);
            var columns = new List<string> { "CIN" };
            columns.AddRange(criteria.Select(c => c.Name));
            if (input.AssessmentType == RubricAssessmentType.Peer)
                columns.Add("AssessorId");

            if (!CsvFile.TryRead(uploadedFile, ModelState, out var csvReader, columns.ToArray()))
                return ImportForm(input);

            // Canvas exports use Student, while existing rubric imports use Name.
            var nameColumn = csvReader.HasColumn("Name") ? "Name" : "Student";
            if (!csvReader.HasColumn(nameColumn))
            {
                ModelState.AddModelError("", "Include a Name or Student column in the CSV file.");
                return ImportForm(input);
            }

            var ratingMaps = new Dictionary<string, int>[criteria.Count];
            for (int i = 0; i < criteria.Count; i++)
            {
                ratingMaps[i] = new Dictionary<string, int>();
                foreach (var rating in criteria[i].Ratings)
                    ratingMaps[i][rating.Value.ToString()] = rating.Id;
            }

            var idMap = new Dictionary<string, int>(); // map Canvas Id to Person Id

            while (csvReader.Next())
            {
                var person = GetOrCreatePerson(csvReader, nameColumn); // Get the Evaluatee

                int evaluatorId = input.InstructorId; // Get the Evaluator
                if (input.AssessmentType == RubricAssessmentType.Peer)
                {
                    var assessorId = csvReader.Get("AssessorId");
                    if (!idMap.ContainsKey(assessorId))
                    {
                        var assessor = _personService.GetPersonByCanvasId(int.Parse(assessorId));
                        idMap[assessorId] = assessor.Id;
                    }
                    evaluatorId = idMap[assessorId];
                }

                for (int i = 0; i < criteria.Count; ++i)
                {
                    _rubricDataService.AddRubricDataPoint(new RubricDataPoint
                    {
                        Year = term.Year,
                        Term = new Term(input.TermCode), // use term here seems to cause all but one data point to have null TermCode
                        CourseId = input.CourseId,
                        AssessmentType = input.AssessmentType,
                        EvaluatorId = evaluatorId,
                        EvaluateeId = person.Id,
                        RubricId = input.RubricId,
                        CriterionId = criteria[i].Id,
                        RatingId = ratingMaps[i][csvReader.Get(criteria[i].Name)],
                        Comments = csvReader.HasColumn("Comments") ? csvReader.Get("Comments") : null
                    });
                }
            }
            _rubricDataService.SaveChanges();

            return RedirectToAction("Section", "Assessment", new
            {
                area = "Rubric",
                rubricId = input.RubricId,
                courseId = input.CourseId,
                termCode = input.TermCode
            });
        }

        private Person GetOrCreatePerson(ITableReader csvReader, string nameColumn)
        {
            var cin = csvReader.Get("CIN");
            var person = _personService.GetPersonByCampusId(cin);
            if (person == null)
            {
                var (firstName, lastName) = Utils.SplitName(csvReader.Get(nameColumn));
                person = new Person
                {
                    CampusId = cin,
                    FirstName = firstName,
                    LastName = lastName
                };
                _personService.AddPerson(person);
                _logger.LogInformation("New person [{cin}, {firstName} {lastName}] created during import.", cin, firstName, lastName);
            }

            return person;
        }
    }
}

namespace Ascent.Models
{
    public class RubricDataImportInputModel
    {
        [Display(Name = "Rubric")]
        public int RubricId { get; set; }

        [Display(Name = "Assessment Type")]
        public RubricAssessmentType AssessmentType { get; set; } = RubricAssessmentType.Instructor;

        public int TermCode { get; set; }

        public int CourseId { get; set; }

        public int InstructorId { get; set; }
    }
}
