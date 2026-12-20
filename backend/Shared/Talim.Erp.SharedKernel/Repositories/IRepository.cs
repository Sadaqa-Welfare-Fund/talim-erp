using Ardalis.Specification;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.SharedKernel.Repositories;

public interface IRepository<T> : IRepositoryBase<T>
    where T : class, IAggregateRoot
{
}


