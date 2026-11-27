using EcoRoad.Shared.Domain.Model.Entities;

namespace EcoRoad.Incidents.Domain.Model.Entities;

/// <summary>
/// Verifiable evidence recorded on site, such as a photograph or a field report.
/// </summary>
/// <remarks>
/// Evidence is immutable once recorded and is only created through the <c>EnvironmentalIncident</c> aggregate.
/// </remarks>
public class FieldEvidence : IAuditableEntity
{
    /// <summary>
    /// Parameterless constructor required by Entity Framework Core.
    /// </summary>
    private FieldEvidence()
    {
    }

    /// <summary>
    /// Records a piece of field evidence.
    /// </summary>
    /// <param name="incidentId">Identifier of the incident.</param>
    /// <param name="notes">Description of what the evidence shows.</param>
    /// <param name="fileUrl">Optional address of the uploaded file.</param>
    /// <param name="registeredByUserId">Identifier of the user that records it.</param>
    /// <param name="now">Current UTC date and time.</param>
    internal FieldEvidence(string incidentId, string notes, string? fileUrl, string registeredByUserId, DateTime now,
        string? fileName = null, string? contentType = null, byte[]? fileData = null, string? sha256 = null)
    {
        Id = Guid.NewGuid().ToString();
        IncidentId = incidentId;
        Notes = IncidentsRules.Require(notes, "Notes", 1000, "EVIDENCE_REQUIRED");
        FileUrl = IncidentsRules.OptionalFileUrl(fileUrl);
        FileName = fileName;
        ContentType = contentType;
        FileData = fileData;
        Sha256 = sha256;
        RegisteredByUserId = IncidentsRules.Require(registeredByUserId, "Registered by", 36, "INVALID_EVIDENCE");
        RecordedAt = now;
    }

    /// <summary>Gets the unique identifier of the evidence.</summary>
    public string Id { get; private set; } = string.Empty;

    /// <summary>Gets the identifier of the incident.</summary>
    public string IncidentId { get; private set; } = string.Empty;

    /// <summary>Gets the identifier of the user that recorded the evidence.</summary>
    public string RegisteredByUserId { get; private set; } = string.Empty;

    /// <summary>Gets the address of the uploaded file, if any.</summary>
    public string? FileUrl { get; private set; }

    /// <summary>Original file name of an uploaded attachment.</summary>
    public string? FileName { get; private set; }

    /// <summary>Validated MIME type of the attachment.</summary>
    public string? ContentType { get; private set; }

    /// <summary>Attachment bytes persisted with this evidence in MySQL.</summary>
    public byte[]? FileData { get; private set; }

    /// <summary>SHA-256 digest of the persisted bytes.</summary>
    public string? Sha256 { get; private set; }

    /// <summary>Gets the description of what the evidence shows.</summary>
    public string Notes { get; private set; } = string.Empty;

    /// <summary>Gets the UTC date when the evidence was recorded.</summary>
    public DateTime RecordedAt { get; private set; }

    /// <inheritdoc />
    public DateTime? CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTime? UpdatedAt { get; set; }
}
