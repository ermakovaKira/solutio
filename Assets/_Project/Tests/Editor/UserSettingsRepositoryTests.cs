using System;
using NUnit.Framework;
using Solutio.Settings;

namespace Solutio.Tests
{
    /// <summary>Интеграционные тесты UserSettingsRepository на временной копии базы.</summary>
    public sealed class UserSettingsRepositoryTests
    {
        private TestDatabase _env;
        private UserSettingsRepository _repository;

        [SetUp]
        public void SetUp()
        {
            _env = new TestDatabase();
            _repository = new UserSettingsRepository(_env.Db);
        }

        [TearDown]
        public void TearDown()
        {
            _env.Dispose();
        }

        [Test]
        public void Constructor_NullDatabase_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new UserSettingsRepository(null));
        }

        [Test]
        public void LoadOrCreate_NewUser_CreatesDefaultRow()
        {
            int userId = _env.SeedUser("settings_new");

            UserSettings settings = _repository.LoadOrCreate(userId);

            Assert.AreEqual(MatchCatalog.DefaultDifficulty, settings.Difficulty);
            Assert.AreEqual(MatchCatalog.DefaultMapKey, settings.MapKey);
            Assert.AreEqual(MatchCatalog.DefaultFpsLimit, settings.FpsLimit);
            Assert.AreEqual(1, _env.CountRows("user_settings", userId));
        }

        [Test]
        public void SaveThenLoad_RoundTripsValues()
        {
            int userId = _env.SeedUser("settings_rt");
            UserSettings toSave = new UserSettings(userId, AiDifficulty.Hard, "CathedralRuins", 240);

            Assert.IsTrue(_repository.Save(toSave));
            UserSettings loaded = _repository.LoadOrCreate(userId);

            Assert.AreEqual(AiDifficulty.Hard, loaded.Difficulty);
            Assert.AreEqual("CathedralRuins", loaded.MapKey);
            Assert.AreEqual(240, loaded.FpsLimit);
        }

        [Test]
        public void Save_InvalidValues_AreSanitizedBeforeWrite()
        {
            int userId = _env.SeedUser("settings_bad");
            UserSettings toSave = new UserSettings(userId, AiDifficulty.Normal, "NoSuchMap", 999);

            Assert.IsTrue(_repository.Save(toSave));
            UserSettings loaded = _repository.LoadOrCreate(userId);

            Assert.AreEqual(MatchCatalog.DefaultMapKey, loaded.MapKey);
            Assert.AreEqual(MatchCatalog.DefaultFpsLimit, loaded.FpsLimit);
        }

        [Test]
        public void Save_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _repository.Save(null));
        }

        [Test]
        public void LoadOrCreate_InvalidUserId_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _repository.LoadOrCreate(0));
        }
    }
}
