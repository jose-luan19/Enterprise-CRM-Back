using Domain.Entities.AbstractEntities;

namespace Domain.Entities
{
    public class Organization : ActivatableEntity
    {
        public required string Name { get; set; }
        public string? Slug { get; set; }
        public required string Document { get; set; }
    }
}
