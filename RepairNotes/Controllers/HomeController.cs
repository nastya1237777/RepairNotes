using Microsoft.AspNetCore.Mvc;
using Npgsql;
using System.ComponentModel.DataAnnotations;

namespace RepairPlanner.Controllers
{
    public class HomeController : Controller
    {
        private readonly IConfiguration _configuration;

        public HomeController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public IActionResult Index()
        {
            // ПРОВЕРЯЕМ СЕССИЮ
            var userId = HttpContext.Session.GetInt32("UserId");
            var userName = HttpContext.Session.GetString("UserName");

            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var model = new DashboardViewModel
            {
                UserName = userName ?? "Пользователь",
                UserId = userId ?? 0
            };

            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");

                using (var connection = new NpgsqlConnection(connectionString))
                {
                    connection.Open();

                    // Получаем проекты ТОЛЬКО текущего пользователя
                    var projectsQuery = @"
                SELECT p.id, p.название, p.статус, p.дата_начала, p.срок_завершения, p.бюджет,
                       COUNT(DISTINCT e.id) as количество_этапов
                FROM проекты p
                LEFT JOIN этапы e ON p.id = e.проект_id
                WHERE p.пользователь_id = @UserId
                GROUP BY p.id, p.название, p.статус, p.дата_начала, p.срок_завершения, p.бюджет
                ORDER BY p.дата_начала DESC";

                    using (var command = new NpgsqlCommand(projectsQuery, connection))
                    {
                        command.Parameters.AddWithValue("@UserId", userId);

                        using (var reader = command.ExecuteReader())
                        {
                            var projects = new List<ProjectInfo>();
                            while (reader.Read())
                            {
                                projects.Add(new ProjectInfo
                                {
                                    Id = reader.GetInt32(0),
                                    Title = reader.GetString(1),
                                    Status = reader.GetInt32(2),
                                    StartDate = reader.IsDBNull(3) ? null : reader.GetDateTime(3),
                                    Deadline = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                                    Budget = reader.IsDBNull(5) ? 0 : reader.GetDecimal(5),
                                    StagesCount = reader.GetInt32(6)
                                });
                            }
                            model.Projects = projects;
                            model.TotalProjects = projects.Count;
                        }
                    }

                    // Получаем дедлайны ТОЛЬКО текущего пользователя
                    var deadlinesQuery = @"
                SELECT e.название, p.название as проект_название, e.план_окончания,
                       (e.план_окончания - CURRENT_DATE) as дней_осталось
                FROM этапы e
                JOIN проекты p ON e.проект_id = p.id
                WHERE p.пользователь_id = @UserId
                  AND e.план_окончания >= CURRENT_DATE 
                  AND e.план_окончания <= CURRENT_DATE + INTERVAL '7 days'
                  AND e.статус != 2
                ORDER BY e.план_окончания
                LIMIT 5";

                    using (var command = new NpgsqlCommand(deadlinesQuery, connection))
                    {
                        command.Parameters.AddWithValue("@UserId", userId);

                        using (var reader = command.ExecuteReader())
                        {
                            var deadlines = new List<DeadlineInfo>();
                            while (reader.Read())
                            {
                                deadlines.Add(new DeadlineInfo
                                {
                                    StageName = reader.GetString(0),
                                    ProjectName = reader.GetString(1),
                                    EndDate = reader.GetDateTime(2),
                                    DaysLeft = reader.GetInt32(3)
                                });
                            }
                            model.NearDeadlines = deadlines;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Если ошибка - покажем пустые данные
                model.Projects = new List<ProjectInfo>();
                model.NearDeadlines = new List<DeadlineInfo>();
            }

            return View(model);
        }

        // Если добавляешь в HomeController.cs
        public IActionResult CreateProject()
        {
            ViewData["HideNavbar"] = true;

            // Проверяем авторизацию
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            ViewBag.UserId = userId;
            return View();
        }

        [HttpPost]
        public IActionResult CreateProject(CreateProjectModel model)
        {
            try
            {
                var userId = HttpContext.Session.GetInt32("UserId");
                if (userId == null)
                {
                    return RedirectToAction("Login", "Auth");
                }

                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                using (var connection = new NpgsqlConnection(connectionString))
                {
                    connection.Open();

                    // Создаем проект
                    var query = @"
                INSERT INTO проекты (название, описание, статус, дата_начала, срок_завершения, бюджет, пользователь_id)
                VALUES (@Title, @Description, @Status, @StartDate, @Deadline, @Budget, @UserId)
                RETURNING id";

                    using (var command = new NpgsqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@Title", model.Title);
                        command.Parameters.AddWithValue("@Description", model.Description ?? "");
                        command.Parameters.AddWithValue("@Status", model.Status);

                        if (!string.IsNullOrEmpty(model.StartDate) && DateTime.TryParse(model.StartDate, out DateTime startDate))
                        {
                            command.Parameters.AddWithValue("@StartDate", startDate);
                        }
                        else
                        {
                            command.Parameters.AddWithValue("@StartDate", DBNull.Value);
                        }

                        if (!string.IsNullOrEmpty(model.Deadline) && DateTime.TryParse(model.Deadline, out DateTime deadline))
                        {
                            command.Parameters.AddWithValue("@Deadline", deadline);
                        }
                        else
                        {
                            command.Parameters.AddWithValue("@Deadline", DBNull.Value);
                        }

                        command.Parameters.AddWithValue("@Budget", model.Budget ?? 0);
                        command.Parameters.AddWithValue("@UserId", userId.Value);

                        var projectId = Convert.ToInt32(command.ExecuteScalar());

                        // Создаем стандартные этапы для нового проекта
                        CreateDefaultStages(connection, projectId);

                        return RedirectToAction("Details", "Project", new { id = projectId });
                    }
                }
            }
            catch (Exception ex)
            {
                ViewBag.ErrorMessage = $"Ошибка при создании проекта: {ex.Message}";
                ViewBag.UserId = HttpContext.Session.GetInt32("UserId");
                return View(model);
            }
        }

        private void CreateDefaultStages(NpgsqlConnection connection, int projectId)
        {
            var defaultStages = new[]
            {
        new { Title = "Планирование", Status = 0 },
        new { Title = "Закупка материалов", Status = 0 },
        new { Title = "Подготовительные работы", Status = 0 },
        new { Title = "Основные работы", Status = 0 },
        new { Title = "Завершающие работы", Status = 0 }
    };

            foreach (var stage in defaultStages)
            {
                var query = @"
            INSERT INTO этапы (название, статус, проект_id)
            VALUES (@Title, @Status, @ProjectId)";

                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@Title", stage.Title);
                    command.Parameters.AddWithValue("@Status", stage.Status);
                    command.Parameters.AddWithValue("@ProjectId", projectId);
                    command.ExecuteNonQuery();
                }
            }
        }
    }



    public class DashboardViewModel
    {
        public string UserName { get; set; }
        public int UserId { get; set; }
        public int TotalProjects { get; set; }
        public List<ProjectInfo> Projects { get; set; } = new List<ProjectInfo>();
        public List<DeadlineInfo> NearDeadlines { get; set; } = new List<DeadlineInfo>();
    }

    public class ProjectInfo
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public int Status { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? Deadline { get; set; }
        public decimal Budget { get; set; }
        public string UserName { get; set; }
        public int StagesCount { get; set; }
    }

    public class DeadlineInfo
    {
        public string StageName { get; set; }
        public string ProjectName { get; set; }
        public DateTime EndDate { get; set; }
        public int DaysLeft { get; set; }
    }

    // Модель для создания проекта
    public class CreateProjectModel
    {
        [Required(ErrorMessage = "Название проекта обязательно")]
        public string Title { get; set; }

        public string Description { get; set; }

        [Required(ErrorMessage = "Статус обязателен")]
        public int Status { get; set; } = 0;

        public string StartDate { get; set; }
        public string Deadline { get; set; }

        [Range(0, 1000000000, ErrorMessage = "Бюджет должен быть положительным числом")]
        public decimal? Budget { get; set; }
    }
}