using Domain.Entities.AbstractEntities;

namespace Domain.Entities
{
    public class Organization : ActivatableEntity
    {
        public string Name { get; private set; } = null!;
        public string? Slug { get; private set; }
        public string Document { get; private set; } = null!;
    }
}
