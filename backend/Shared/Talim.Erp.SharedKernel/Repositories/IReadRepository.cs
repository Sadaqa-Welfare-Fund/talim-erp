using Ardalis.Specification;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.SharedKernel.Repositories;

public interface IReadRepository<T> : IReadRepositoryBase<T>
    where T : class, IAggregateRoot
{
}


