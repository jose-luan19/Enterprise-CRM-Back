using Domain.Interfaces;

namespace Domain.Entities.AbstractEntities
{
    public abstract class ActivatableEntity : BaseEntity, IActivatable
    {
        public bool IsActive { get; private set; } = true;

        public void Activate() => IsActive = true;

        public void Deactivate() => IsActive = false;
    }
}
