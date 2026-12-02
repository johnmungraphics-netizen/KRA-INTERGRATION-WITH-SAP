// SAPS4HANA.TIMS.Core/Interfaces/IDocumentService.cs
using SAPS4HANA.TIMS.Core.Models;

namespace SAPS4HANA.TIMS.Core.Interfaces
{
    public interface IDocumentService
{
    Task<List<Document>> GetPendingDocuments();
    Task<bool> UpdateFiscalizationStatus(string docNum, FiscalResponse response);
    Task<bool> MarkDocumentAsFailed(string docNum, string error);
    Task<bool> DeleteDocument(string docNum); // Add this method to the interface


        Task<bool> UpdateDocumentTypes(DocumentTypesRequest request);
        Task<DocumentTypesResponse> GetDocumentTypes();



    }
}