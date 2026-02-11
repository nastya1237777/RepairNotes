using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Npgsql;
using System.ComponentModel.DataAnnotations;
using RepairNotes.Models; 

namespace RepairPlanner.Controllers
{
    public class AuthController : Controller
    {
        private readonly IConfiguration _configuration;

        public AuthController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public IActionResult Login(LoginModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");

                using (var connection = new NpgsqlConnection(connectionString))
                {
                    connection.Open();

                    var query = "SELECT id, имя FROM пользователи WHERE email = @Email AND пароль = @Password";

                    using (var command = new NpgsqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@Email", model.Email);
                        command.Parameters.AddWithValue("@Password", model.Password);

                        using (var reader = command.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                var userId = reader.GetInt32(0);
                                var userName = reader.GetString(1);

                                // СОХРАНЯЕМ В СЕССИЮ
                                HttpContext.Session.SetInt32("UserId", userId);
                                HttpContext.Session.SetString("UserName", userName);

                                return RedirectToAction("Index", "Home");
                            }
                            else
                            {
                                ViewBag.ErrorMessage = "Неверный email или пароль";
                                return View(model);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ViewBag.ErrorMessage = $"Ошибка: {ex.Message}";
                return View(model);
            }
        }

        // Метод для отображения формы регистрации
        public IActionResult Register()
        {
            ViewData["HideNavbar"] = true;
            return View();
        }

        [HttpPost]
        public IActionResult Register(RegisterModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");

                using (var connection = new NpgsqlConnection(connectionString))
                {
                    connection.Open();

                    // Проверяем, нет ли уже пользователя с таким email
                    var checkQuery = "SELECT COUNT(*) FROM пользователи WHERE email = @Email";

                    using (var checkCommand = new NpgsqlCommand(checkQuery, connection))
                    {
                        checkCommand.Parameters.AddWithValue("@Email", model.Email);
                        var userCount = Convert.ToInt32(checkCommand.ExecuteScalar());

                        if (userCount > 0)
                        {
                            ModelState.AddModelError("Email", "Пользователь с таким email уже существует");
                            return View(model);
                        }
                    }

                    // Создаем нового пользователя
                    var insertQuery = @"
                INSERT INTO пользователи (email, пароль, имя)
                VALUES (@Email, @Password, @Name)
                RETURNING id";

                    using (var command = new NpgsqlCommand(insertQuery, connection))
                    {
                        command.Parameters.AddWithValue("@Email", model.Email);
                        command.Parameters.AddWithValue("@Password", model.Password); // В реальном приложении пароль нужно хэшировать!
                        command.Parameters.AddWithValue("@Name", model.Name);

                        var userId = Convert.ToInt32(command.ExecuteScalar());

                        // Автоматически входим после регистрации
                        HttpContext.Session.SetInt32("UserId", userId);
                        HttpContext.Session.SetString("UserName", model.Name);

                        return RedirectToAction("Index", "Home");
                    }
                }
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"Ошибка при регистрации: {ex.Message}");
                return View(model);
            }
        }
    }
    // Модель для регистрации
    public class RegisterModel
    {
        [Required(ErrorMessage = "Email обязателен")]
        [EmailAddress(ErrorMessage = "Некорректный формат email")]
        [Display(Name = "Email")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Пароль обязателен")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Пароль должен быть от 6 до 100 символов")]
        [DataType(DataType.Password)]
        [Display(Name = "Пароль")]
        public string Password { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Подтверждение пароля")]
        [Compare("Password", ErrorMessage = "Пароли не совпадают")]
        public string ConfirmPassword { get; set; }

        [Required(ErrorMessage = "ФИО обязательно")]
        [Display(Name = "ФИО")]
        public string Name { get; set; }
    }
}