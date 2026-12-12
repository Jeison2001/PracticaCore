using Domain.Common.Entrepreneurship;
using Domain.Entities;
using Domain.Interfaces.Common;
using Domain.Common;

namespace Domain.Interfaces.Repositories
{
    public interface IEntrepreneurshipRepository : IRepository<Entrepreneurship, int>, IScopedService
    {
        Task<EntrepreneurshipWithDetails?> GetWithDetailsAsync(int id);

        /// <summary>
        /// Paginación keyset opcional: con cursor (cursorCreatedAt, cursorId) la paginación es
        /// por cursor (CreatedAt DESC, Id DESC) con coste constante en cualquier profundidad;
        /// skipTotalCount omite el COUNT (TotalRecords = -1). Sin cursor: OFFSET + COUNT clásico.
        /// </summary>
        Task<PaginatedResult<EntrepreneurshipWithDetails>> GetAllWithDetailsPaginatedAsync(
            int pageNumber,
            int pageSize,
            string sortBy,
            bool isDescending,
            Dictionary<string, string> filters,
            CancellationToken cancellationToken = default,
            long? cursorId = null,
            DateTimeOffset? cursorCreatedAt = null,
            bool skipTotalCount = false);

        Task<List<EntrepreneurshipWithDetails>> GetByUserAsync(int userId, bool? status = null, CancellationToken cancellationToken = default);

        Task<PaginatedResult<EntrepreneurshipWithDetails>> GetByTeacherAsync(
            int teacherId,
            int pageNumber,
            int pageSize,
            string sortBy,
            bool isDescending,
            Dictionary<string, string> filters,
            CancellationToken cancellationToken = default,
            long? cursorId = null,
            DateTimeOffset? cursorCreatedAt = null,
            bool skipTotalCount = false);
    }
}
