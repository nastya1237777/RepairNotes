using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace RepairPlanner.Controllers
{
    public class ProjectController : Controller
    {
        private readonly IConfiguration _configuration;


        public ProjectController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public IActionResult Details(int id) //показывает странмцу проектА одного
        {

            ViewData["HideNavbar"] = true;

            // Проверяем авторизацию
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var model = new ProjectDetailsViewModel();

            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");

                using (var connection = new NpgsqlConnection(connectionString))
                {
                    connection.Open();

                    // Получаем данные проекта
                    var projectQuery = @"
                        SELECT название, описание, статус, дата_начала, срок_завершения, бюджет 
                        FROM проекты 
                        WHERE id = @ProjectId AND пользователь_id = @UserId";

                    using (var command = new NpgsqlCommand(projectQuery, connection))
                    {
                        command.Parameters.AddWithValue("@ProjectId", id);
                        command.Parameters.AddWithValue("@UserId", userId);

                        using (var reader = command.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                model.Id = id;
                                model.Title = reader.GetString(0);
                                model.Description = reader.IsDBNull(1) ? "" : reader.GetString(1);
                                model.Status = reader.GetInt32(2);
                                model.StartDate = reader.IsDBNull(3) ? null : reader.GetDateTime(3);
                                model.Deadline = reader.IsDBNull(4) ? null : reader.GetDateTime(4);
                                model.Budget = reader.IsDBNull(5) ? 0 : reader.GetDecimal(5);
                            }
                            else
                            {
                                return RedirectToAction("Index", "Home");
                            }
                        }
                    }

                    // Получаем этапы проекта
                    var stagesQuery = @"
                        SELECT id, название, описание, статус, план_начала, план_окончания, ответственный
                        FROM этапы 
                        WHERE проект_id = @ProjectId 
                        ORDER BY id";  // Убери ORDER BY порядок если его нет

                    using (var command = new NpgsqlCommand(stagesQuery, connection))
                    {
                        command.Parameters.AddWithValue("@ProjectId", id);

                        using (var reader = command.ExecuteReader())
                        {
                            var stages = new List<StageInfo>();
                            while (reader.Read())
                            {
                                stages.Add(new StageInfo
                                {
                                    Id = reader.GetInt32(0),
                                    Title = reader.GetString(1),
                                    Description = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                    Status = reader.GetInt32(3),
                                    PlannedStartDate = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                                    PlannedEndDate = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                                    Responsible = reader.IsDBNull(6) ? "" : reader.GetString(6)
                                });
                            }
                            model.Stages = stages;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Обработка ошибки
            }

            return View(model);
        }

        [HttpPost]
        public IActionResult CalculateBudget(int projectId) //калькулятор бюджета
        {
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");

                using (var connection = new NpgsqlConnection(connectionString))
                {
                    connection.Open();

                    // Рассчитываем бюджет из материалов
                    var budgetQuery = @"
                        SELECT COALESCE(SUM(m.количество * m.цена), 0)
                        FROM материалы m
                        JOIN этапы e ON m.этап_id = e.id
                        WHERE e.проект_id = @ProjectId";

                    using (var command = new NpgsqlCommand(budgetQuery, connection))
                    {
                        command.Parameters.AddWithValue("@ProjectId", projectId);
                        var calculatedBudget = command.ExecuteScalar() as decimal? ?? 0;

                        // Обновляем бюджет проекта
                        var updateQuery = "UPDATE проекты SET бюджет = @Budget WHERE id = @ProjectId";
                        using (var updateCommand = new NpgsqlCommand(updateQuery, connection))
                        {
                            updateCommand.Parameters.AddWithValue("@Budget", calculatedBudget);
                            updateCommand.Parameters.AddWithValue("@ProjectId", projectId);
                            updateCommand.ExecuteNonQuery();
                        }

                        return Json(new { success = true, budget = calculatedBudget });
                    }
                }
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        // изменение статуса
        public IActionResult UpdateStatus(int projectId, int status)
        {
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");

                using (var connection = new NpgsqlConnection(connectionString))
                {
                    connection.Open();

                    var query = "UPDATE проекты SET статус = @Status WHERE id = @ProjectId";

                    using (var command = new NpgsqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@Status", status);
                        command.Parameters.AddWithValue("@ProjectId", projectId);
                        command.ExecuteNonQuery();
                    }
                }

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        // Добавь этот метод для отображения формы этапа (подформа)
        public IActionResult AddStage(int projectId)
        {//get        
            ViewData["HideNavbar"] = true;

            // Проверяем авторизацию
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            // Проверяем что проект принадлежит пользователю
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                using (var connection = new NpgsqlConnection(connectionString))
                {
                    connection.Open();
                    var query = "SELECT COUNT(*) FROM проекты WHERE id = @ProjectId AND пользователь_id = @UserId";
                    using (var command = new NpgsqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@ProjectId", projectId);
                        command.Parameters.AddWithValue("@UserId", userId);
                        var count = Convert.ToInt32(command.ExecuteScalar());

                        if (count == 0)
                        {
                            return RedirectToAction("Index", "Home");
                        }
                    }
                }
            }
            catch
            {
                return RedirectToAction("Index", "Home");
            }

            ViewBag.ProjectId = projectId;
            return View();
        }

        // этот метод для сохранения этапа (подформа)
        [HttpPost]
        public IActionResult AddStage(AddStageModel model)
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

                    // Проверка принадлежности проекта
                    var checkQuery = "SELECT COUNT(*) FROM проекты WHERE id = @ProjectId AND пользователь_id = @UserId";
                    using (var checkCommand = new NpgsqlCommand(checkQuery, connection))
                    {
                        checkCommand.Parameters.AddWithValue("@ProjectId", model.ProjectId);
                        checkCommand.Parameters.AddWithValue("@UserId", userId);
                        var count = Convert.ToInt32(checkCommand.ExecuteScalar());

                        if (count == 0)
                        {
                            return RedirectToAction("Index", "Home");
                        }
                    }

                    int stageId = 0;

                    // Добавляем этап в базу данных (ИСПРАВЛЕНО!)
                    var insertQuery = @"
                INSERT INTO этапы (название, описание, статус, план_начала, план_окончания, 
                                   ответственный, проект_id)
                VALUES (@Title, @Description, @Status, @StartDate, @EndDate, @Responsible, @ProjectId)
                RETURNING id";

                    using (var command = new NpgsqlCommand(insertQuery, connection))
                    {
                        command.Parameters.AddWithValue("@Title", model.Title);
                        command.Parameters.AddWithValue("@Description", model.Description ?? "");
                        command.Parameters.AddWithValue("@Status", model.Status);

                        // Обрабатываем даты
                        if (!string.IsNullOrEmpty(model.StartDate) && DateTime.TryParse(model.StartDate, out DateTime startDate))
                        {
                            command.Parameters.AddWithValue("@StartDate", startDate);
                        }
                        else
                        {
                            command.Parameters.AddWithValue("@StartDate", DBNull.Value);
                        }

                        if (!string.IsNullOrEmpty(model.EndDate) && DateTime.TryParse(model.EndDate, out DateTime endDate))
                        {
                            command.Parameters.AddWithValue("@EndDate", endDate);
                        }
                        else
                        {
                            command.Parameters.AddWithValue("@EndDate", DBNull.Value);
                        }

                        command.Parameters.AddWithValue("@Responsible", model.Responsible ?? "");
                        command.Parameters.AddWithValue("@ProjectId", model.ProjectId);

                        // ТОЛЬКО ОДИН ExecuteScalar() - он возвращает ID и добавляет запись!
                        stageId = Convert.ToInt32(command.ExecuteScalar());
                        Console.WriteLine($"Создан этап ID: {stageId}");
                    }

                    // Сохраняем материалы если они есть
                    if (model.MaterialNames != null && model.MaterialNames.Count > 0)
                    {
                        for (int i = 0; i < model.MaterialNames.Count; i++)
                        {
                            if (!string.IsNullOrEmpty(model.MaterialNames[i]))
                            {
                                // УБРАТЬ "единица" если её нет в таблице
                                var materialQuery = @"
                            INSERT INTO материалы (название, количество, цена, этап_id)
                            VALUES (@Name, @Quantity, @Price, @StageId)";

                                using (var materialCommand = new NpgsqlCommand(materialQuery, connection))
                                {
                                    materialCommand.Parameters.AddWithValue("@Name", model.MaterialNames[i]);

                                    // Безопасно получаем значения
                                    decimal quantity = 0;
                                    if (model.MaterialQuantities != null && i < model.MaterialQuantities.Count)
                                    {
                                        quantity = model.MaterialQuantities[i];
                                    }

                                    decimal price = 0;
                                    if (model.MaterialPrices != null && i < model.MaterialPrices.Count)
                                    {
                                        price = model.MaterialPrices[i];
                                    }

                                    materialCommand.Parameters.AddWithValue("@Quantity", quantity);
                                    materialCommand.Parameters.AddWithValue("@Price", price);
                                    materialCommand.Parameters.AddWithValue("@StageId", stageId);

                                    materialCommand.ExecuteNonQuery();
                                    Console.WriteLine($"Добавлен материал: {model.MaterialNames[i]}");
                                }
                            }
                        }
                    }
                }

                // После успешного сохранения переходим обратно на страницу проекта
                return RedirectToAction("Details", new { id = model.ProjectId });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка: {ex.Message}");
                ViewBag.ErrorMessage = $"Ошибка при сохранении: {ex.Message}";
                ViewBag.ProjectId = model.ProjectId;
                return View("AddStage", model);
            }
        }

        // Метод для отображения формы редактирования этапа (форма добавления этапа)
        public IActionResult EditStage(int stageId)
        {
            ViewData["HideNavbar"] = true;

            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                using (var connection = new NpgsqlConnection(connectionString))
                {
                    connection.Open();

                    // Получаем данные этапа
                    var query = @"
                SELECT e.id, e.название, e.описание, e.статус, e.план_начала, e.план_окончания, 
                       e.ответственный, e.проект_id
                FROM этапы e
                JOIN проекты p ON e.проект_id = p.id
                WHERE e.id = @StageId AND p.пользователь_id = @UserId";

                    using (var command = new NpgsqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@StageId", stageId);
                        command.Parameters.AddWithValue("@UserId", userId);

                        using (var reader = command.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                var model = new EditStageModel
                                {
                                    Id = reader.GetInt32(0),
                                    Title = reader.GetString(1),
                                    Description = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                    Status = reader.GetInt32(3),
                                    StartDate = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                                    EndDate = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                                    Responsible = reader.IsDBNull(6) ? "" : reader.GetString(6),
                                    ProjectId = reader.GetInt32(7)
                                };

                                // Загружаем материалы этапа
                                reader.Close();
                                LoadMaterials(connection, model);

                                ViewBag.ProjectId = model.ProjectId;
                                return View(model);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Обработка ошибки
            }

            return RedirectToAction("Index", "Home");
        }

        private void LoadMaterials(NpgsqlConnection connection, EditStageModel model)
        {
            var materialsQuery = @"
        SELECT id, название, количество, цена, единица 
        FROM материалы 
        WHERE этап_id = @StageId";

            using (var command = new NpgsqlCommand(materialsQuery, connection))
            {
                command.Parameters.AddWithValue("@StageId", model.Id);

                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        model.Materials.Add(new MaterialEditModel
                        {
                            Id = reader.GetInt32(0),
                            Name = reader.GetString(1),
                            Quantity = reader.GetDecimal(2),
                            Price = reader.GetDecimal(3),
                            Unit = reader.IsDBNull(4) ? "шт" : reader.GetString(4)
                        });
                    }
                }
            }
        }

        // Метод для обновления этапа
        [HttpPost]
        public IActionResult EditStage(EditStageModel model)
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

                    // Проверяем принадлежность этапа пользователю
                    var checkQuery = @"
                SELECT COUNT(*) 
                FROM этапы e
                JOIN проекты p ON e.проект_id = p.id
                WHERE e.id = @StageId AND p.пользователь_id = @UserId";

                    using (var checkCommand = new NpgsqlCommand(checkQuery, connection))
                    {
                        checkCommand.Parameters.AddWithValue("@StageId", model.Id);
                        checkCommand.Parameters.AddWithValue("@UserId", userId);
                        var count = Convert.ToInt32(checkCommand.ExecuteScalar());

                        if (count == 0)
                        {
                            return RedirectToAction("Index", "Home");
                        }
                    }

                    // Обновляем этап
                    var updateQuery = @"
                UPDATE этапы 
                SET название = @Title, описание = @Description, статус = @Status,
                    план_начала = @StartDate, план_окончания = @EndDate, ответственный = @Responsible
                WHERE id = @StageId";

                    using (var command = new NpgsqlCommand(updateQuery, connection))
                    {
                        command.Parameters.AddWithValue("@Title", model.Title);
                        command.Parameters.AddWithValue("@Description", model.Description ?? "");
                        command.Parameters.AddWithValue("@Status", model.Status);

                        if (model.StartDate.HasValue)
                        {
                            command.Parameters.AddWithValue("@StartDate", model.StartDate.Value);
                        }
                        else
                        {
                            command.Parameters.AddWithValue("@StartDate", DBNull.Value);
                        }

                        if (model.EndDate.HasValue)
                        {
                            command.Parameters.AddWithValue("@EndDate", model.EndDate.Value);
                        }
                        else
                        {
                            command.Parameters.AddWithValue("@EndDate", DBNull.Value);
                        }

                        command.Parameters.AddWithValue("@Responsible", model.Responsible ?? "");
                        command.Parameters.AddWithValue("@StageId", model.Id);

                        command.ExecuteNonQuery();
                    }

                    // Обрабатываем материалы
                    ProcessMaterials(connection, model);
                }

                return RedirectToAction("Details", new { id = model.ProjectId });
            }
            catch (Exception ex)
            {
                ViewBag.ErrorMessage = $"Ошибка при сохранении: {ex.Message}";
                ViewBag.ProjectId = model.ProjectId;
                return View("EditStage", model);
            }
        }

        private void ProcessMaterials(NpgsqlConnection connection, EditStageModel model)
        {
            // Удаляем все старые материалы этапа
            var deleteQuery = "DELETE FROM материалы WHERE этап_id = @StageId";
            using (var deleteCommand = new NpgsqlCommand(deleteQuery, connection))
            {
                deleteCommand.Parameters.AddWithValue("@StageId", model.Id);
                deleteCommand.ExecuteNonQuery();
            }

            // Добавляем новые/обновленные материалы
            if (model.Materials != null && model.Materials.Count > 0)
            {
                foreach (var material in model.Materials)
                {
                    if (!string.IsNullOrEmpty(material.Name))
                    {
                        var insertQuery = @"
                    INSERT INTO материалы (название, количество, цена, единица, этап_id)
                    VALUES (@Name, @Quantity, @Price, @Unit, @StageId)";

                        using (var insertCommand = new NpgsqlCommand(insertQuery, connection))
                        {
                            insertCommand.Parameters.AddWithValue("@Name", material.Name);
                            insertCommand.Parameters.AddWithValue("@Quantity", material.Quantity);
                            insertCommand.Parameters.AddWithValue("@Price", material.Price);
                            insertCommand.Parameters.AddWithValue("@Unit", material.Unit ?? "шт");
                            insertCommand.Parameters.AddWithValue("@StageId", model.Id);

                            insertCommand.ExecuteNonQuery();
                        }
                    }
                }
            }
        }
        //метод для удаления этапа
        [HttpPost]
        public IActionResult DeleteStage(int stageId, int projectId)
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

                    // Проверяем принадлежность этапа пользователю
                    var checkQuery = @"
                SELECT COUNT(*) 
                FROM этапы e
                JOIN проекты p ON e.проект_id = p.id
                WHERE e.id = @StageId AND p.пользователь_id = @UserId";

                    using (var checkCommand = new NpgsqlCommand(checkQuery, connection))
                    {
                        checkCommand.Parameters.AddWithValue("@StageId", stageId);
                        checkCommand.Parameters.AddWithValue("@UserId", userId);
                        var count = Convert.ToInt32(checkCommand.ExecuteScalar());

                        if (count == 0)
                        {
                            return RedirectToAction("Index", "Home");
                        }
                    }

                    // Удаляем материалы этапа (каскадно удалятся автоматически если есть CASCADE)
                    var deleteMaterialsQuery = "DELETE FROM материалы WHERE этап_id = @StageId";
                    using (var deleteMaterialsCommand = new NpgsqlCommand(deleteMaterialsQuery, connection))
                    {
                        deleteMaterialsCommand.Parameters.AddWithValue("@StageId", stageId);
                        deleteMaterialsCommand.ExecuteNonQuery();
                    }

                    // Удаляем этап
                    var deleteStageQuery = "DELETE FROM этапы WHERE id = @StageId";
                    using (var deleteStageCommand = new NpgsqlCommand(deleteStageQuery, connection))
                    {
                        deleteStageCommand.Parameters.AddWithValue("@StageId", stageId);
                        deleteStageCommand.ExecuteNonQuery();
                    }
                }

                return RedirectToAction("Details", new { id = projectId });
            }
            catch (Exception ex)
            {
                // Обработка ошибки
                return RedirectToAction("EditStage", new { stageId = stageId });
            }
        }

        [HttpPost]
        public IActionResult UpdateProject([FromBody] UpdateProjectModel model)
        {
            try
            {
                var userId = HttpContext.Session.GetInt32("UserId");
                if (userId == null)
                {
                    return Json(new { success = false, error = "Не авторизован" });
                }

                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                using (var connection = new NpgsqlConnection(connectionString))
                {
                    connection.Open();

                    // Проверяем принадлежность проекта пользователю
                    var checkQuery = "SELECT COUNT(*) FROM проекты WHERE id = @ProjectId AND пользователь_id = @UserId";
                    using (var checkCommand = new NpgsqlCommand(checkQuery, connection))
                    {
                        checkCommand.Parameters.AddWithValue("@ProjectId", model.Id);
                        checkCommand.Parameters.AddWithValue("@UserId", userId);
                        var count = Convert.ToInt32(checkCommand.ExecuteScalar());

                        if (count == 0)
                        {
                            return Json(new { success = false, error = "Проект не найден" });
                        }
                    }

                    // Обновляем проект с правильной обработкой null дат
                    var updateQuery = @"
                UPDATE проекты 
                SET название = @Title, 
                    описание = @Description, 
                    дата_начала = @StartDate, 
                    срок_завершения = @Deadline
                WHERE id = @ProjectId";

                    using (var command = new NpgsqlCommand(updateQuery, connection))
                    {
                        command.Parameters.AddWithValue("@Title", model.Title ?? "");
                        command.Parameters.AddWithValue("@Description", model.Description ?? "");

                        // Правильная обработка null дат
                        if (model.StartDate.HasValue && model.StartDate.Value != DateTime.MinValue)
                        {
                            command.Parameters.AddWithValue("@StartDate", model.StartDate.Value);
                        }
                        else
                        {
                            command.Parameters.AddWithValue("@StartDate", DBNull.Value);
                        }

                        if (model.Deadline.HasValue && model.Deadline.Value != DateTime.MinValue)
                        {
                            command.Parameters.AddWithValue("@Deadline", model.Deadline.Value);
                        }
                        else
                        {
                            command.Parameters.AddWithValue("@Deadline", DBNull.Value);
                        }

                        command.Parameters.AddWithValue("@ProjectId", model.Id);

                        command.ExecuteNonQuery();
                    }
                }

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        // Модель для обновления проекта
        public class UpdateProjectModel
        {
            public int Id { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
            public DateTime? StartDate { get; set; }
            public DateTime? Deadline { get; set; }
        }

        public class ProjectDetailsViewModel
        {
            public int Id { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
            public int Status { get; set; }
            public DateTime? StartDate { get; set; }
            public DateTime? Deadline { get; set; }
            public decimal Budget { get; set; }
            public List<StageInfo> Stages { get; set; } = new List<StageInfo>();
        }

        public class StageInfo
        {
            public int Id { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
            public int Status { get; set; }
            public DateTime? PlannedStartDate { get; set; }
            public DateTime? PlannedEndDate { get; set; }
            public string Responsible { get; set; }
        }

        public class AddStageModel
        {
            public int ProjectId { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
            public int Status { get; set; } = 0; // По умолчанию "Планируется"
            public string StartDate { get; set; }
            public string EndDate { get; set; }
            public string Responsible { get; set; }

            // Добавляем поля для материалов
            public List<string> MaterialNames { get; set; } = new List<string>();
            public List<decimal> MaterialQuantities { get; set; } = new List<decimal>();
            public List<string> MaterialUnits { get; set; } = new List<string>();
            public List<decimal> MaterialPrices { get; set; } = new List<decimal>();
        }

        public class EditStageModel
        {
            public int Id { get; set; }
            public int ProjectId { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
            public int Status { get; set; }
            public DateTime? StartDate { get; set; }
            public DateTime? EndDate { get; set; }
            public string Responsible { get; set; }

            public List<MaterialEditModel> Materials { get; set; } = new List<MaterialEditModel>();
        }

        public class MaterialEditModel
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public decimal Quantity { get; set; }
            public decimal Price { get; set; }
            public string Unit { get; set; } = "шт"; // Добавляем единицу измерения
        }
    }
}