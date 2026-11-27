namespace EcoRoad.Incidents.Domain.Model.Aggregates;

public record IncidentComment(string Id, string Text, string AuthorId, DateTime CreatedAt);
