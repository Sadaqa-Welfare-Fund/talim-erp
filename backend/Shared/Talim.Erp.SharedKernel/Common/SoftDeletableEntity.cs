using Talim.Erp.SharedKernel.Auditing;

namespace Talim.Erp.SharedKernel.Common;

public abstract class SoftDeletableEntity : SoftDeletableEntity<Guid>
{
}

public abstract class SoftDeletableEntity<TId> : AuditableEntity<TId>, ISoftDelete
    where TId : IEquatable<TId>
{
    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedOnUtc { get; private set; }

    public string? DeletedBy { get; private set; }

    public void MarkDeleted(string? userId, DateTimeOffset deletedOnUtc)
    {
        if (IsDeleted)
        {
            return;
        }

        IsDeleted = true;
        DeletedOnUtc = deletedOnUtc;
        DeletedBy = userId;
    }

    public virtual void Restore()
    {
        IsDeleted = false;
        DeletedOnUtc = null;
        DeletedBy = null;
    }
}


