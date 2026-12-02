
//The main function of the file above is to define a background worker service that performs a specific task at regular intervals. This is typically used in applications that require periodic background processing without user interaction.

// SAPS4HANA.TIMS.Core/Interfaces/ILogService.cs
using SAPS4HANA.TIMS.Core.Models;

namespace SAPS4HANA.TIMS.Core.Interfaces
{
    public interface ILogService
    {
        void LogInformation(string message);
        void LogWarning(string message);
        void LogError(string message, Exception ex = null);
        Task<List<ErrorLog>> GetRecentErrors(int count = 100);
    }
}