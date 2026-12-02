// SAPS4HANA.TIMS.Core/Models/SQLiteSettings.cs
namespace SAPS4HANA.TIMS.Core.Models
{
    public class SQLiteSettings
    {
        public string DatabasePath { get; set; }
        public string ConnectionString => $"Data Source={DatabasePath};Mode=ReadWrite;Cache=Shared;";

        public SQLiteSettings()
        {
            // Default constructor
        }

        public SQLiteSettings(string databasePath)
        {
            DatabasePath = databasePath;
        }
    }
}