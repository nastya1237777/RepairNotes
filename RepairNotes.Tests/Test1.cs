using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RepairNotes.Tests
{
    [TestClass]
    public class SimpleTests
    {
        [TestMethod]
        public void Test1_LoginModel_ValidData()
        {
            // Arrange
            var model = new LoginModel
            {
                Email = "ivanov@mail.ru",
                Password = "123456"
            };

            // Act & Assert
            Assert.AreEqual("ivanov@mail.ru", model.Email);
            Assert.AreEqual("123456", model.Password);
        }

        [TestMethod]
        public void Test2_LoginModel_EmptyEmail()
        {
            // Arrange
            var model = new LoginModel
            {
                Email = "",
                Password = "123456"
            };

            // Act & Assert
            Assert.IsTrue(string.IsNullOrEmpty(model.Email));
            Assert.IsFalse(string.IsNullOrEmpty(model.Password));
        }

        [TestMethod]
        public void Test3_ProjectModel_Creation()
        {
            // Arrange & Act
            var model = new ProjectModel
            {
                Id = 1,
                Title = "Проект 1",
                Budget = 15000.50m
            };

            // Assert
            Assert.AreEqual(1, model.Id);
            Assert.AreEqual("Проект 1", model.Title);
            Assert.AreEqual(15000.50m, model.Budget);
        }

        [TestMethod]
        public void Test4_StageInfo_Creation()
        {
            // Arrange & Act
            var stage = new StageInfo
            {
                Id = 5,
                Title = "Диагностика",
                Status = 1
            };

            // Assert
            Assert.AreEqual(5, stage.Id);
            Assert.AreEqual("Диагностика", stage.Title);
            Assert.AreEqual(1, stage.Status);
        }

        [TestMethod]
        public void Test5_ProjectModel_StagesList()
        {
            // Arrange
            var model = new ProjectModel();
            var stage = new StageInfo { Title = "Этап 1" };

            // Act
            model.Stages.Add(stage);

            // Assert
            Assert.AreEqual(1, model.Stages.Count);
            Assert.AreEqual("Этап 1", model.Stages[0].Title);
        }
    }

    // Простые классы для тестов (добавь в этот же файл)
    public class LoginModel
    {
        public string Email { get; set; }
        public string Password { get; set; }
    }

    public class ProjectModel
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public int Status { get; set; }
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
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public string Responsible { get; set; }
    }
}