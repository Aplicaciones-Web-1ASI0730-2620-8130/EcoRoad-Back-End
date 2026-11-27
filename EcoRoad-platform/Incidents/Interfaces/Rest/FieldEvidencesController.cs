using System.Security.Cryptography;
using EcoRoad.Iam.Domain.Model.Aggregates;
using EcoRoad.Iam.Domain.Model.ValueObjects;
using EcoRoad.Iam.Infrastructure.Pipeline.Middleware.Attributes;
using EcoRoad.Iam.Infrastructure.Pipeline.Middleware.Extensions;
using EcoRoad.Incidents.Application.CommandServices;
using EcoRoad.Incidents.Application.QueryServices;
using EcoRoad.Incidents.Domain.Model;
using EcoRoad.Incidents.Domain.Model.Queries;
using EcoRoad.Incidents.Domain.Model.Commands;
using EcoRoad.Incidents.Domain.Model.Aggregates;
using EcoRoad.Incidents.Interfaces.Rest.Resources;
using EcoRoad.Incidents.Interfaces.Rest.Transform;
using EcoRoad.Shared.Domain.Model.Exceptions;
using EcoRoad.Shared.Interfaces.Rest.Resources;
using Microsoft.AspNetCore.Mvc;

namespace EcoRoad.Incidents.Interfaces.Rest;

/// <summary>
/// Endpoints to record and consult the field evidence of an incident.
/// </summary>
[ApiController]
[Route("api/incidents/{incidentId}/evidence")]
[Produces("application/json")]
[Authorize]
public class FieldEvidencesController : ControllerBase
{
    private const int MaxAttachmentBytes = 2_000_000;
    private readonly IEnvironmentalIncidentCommandService _commands;
    private readonly IEnvironmentalIncidentQueryService _queries;

    /// <summary>
    /// Initializes a new instance of the <see cref="FieldEvidencesController" /> class.
    /// </summary>
    /// <param name="commands">Command service of incidents.</param>
    /// <param name="queries">Query service of incidents.</param>
    public FieldEvidencesController(IEnvironmentalIncidentCommandService commands, IEnvironmentalIncidentQueryService queries)
    {
        _commands = commands;
        _queries = queries;
    }

    /// <summary>
    /// Lists the field evidence of an incident, oldest first.
    /// </summary>
    /// <param name="incidentId">Identifier of the incident.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The field evidence.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FieldEvidenceResource>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResource), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEvidence(string incidentId, CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetAuthenticatedUser();
        EnsureCanReadEvidence(actor);
        var incident = await GetOwnedIncidentAsync(incidentId, actor.CompanyId, cancellationToken);
        return Ok(incident.FieldEvidences
            .OrderBy(evidence => evidence.RecordedAt)
            .Select(IncidentResourceAssembler.ToEvidenceResource)
            .ToList());
    }

    /// <summary>
    /// Records a piece of field evidence for an assigned incident.
    /// </summary>
    /// <param name="incidentId">Identifier of the incident.</param>
    /// <param name="resource">Notes and optional file address.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The recorded evidence.</returns>
    [HttpPost]
    [Authorize(Permission.RegisterFieldEvidence)]
    [ProducesResponseType(typeof(FieldEvidenceResource), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResource), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResource), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResource), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RecordEvidence(
        string incidentId,
        [FromBody] RecordFieldEvidenceResource resource,
        CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetAuthenticatedUser();
        await GetOwnedIncidentAsync(incidentId, actor.CompanyId, cancellationToken);
        var evidence = await _commands.Handle(
            new RecordFieldEvidenceCommand(incidentId, resource.Notes, resource.FileUrl, actor.Id),
            cancellationToken);
        return Created(
            $"/api/incidents/{incidentId}/evidence/{evidence.Id}",
            IncidentResourceAssembler.ToEvidenceResource(evidence));
    }

    /// <summary>Uploads a PNG, JPEG or PDF attachment together with its field notes.</summary>
    [HttpPost("upload")]
    [Authorize(Permission.RegisterFieldEvidence)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(2_100_000)]
    [ProducesResponseType(typeof(FieldEvidenceResource), StatusCodes.Status201Created)]
    public async Task<IActionResult> UploadEvidence(string incidentId, [FromForm] string notes,
        [FromForm] IFormFile file, CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetAuthenticatedUser();
        await GetOwnedIncidentAsync(incidentId, actor.CompanyId, cancellationToken);
        if (file == null || file.Length == 0 || file.Length > MaxAttachmentBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge,
                new ErrorResource("INVALID_ATTACHMENT_SIZE", "Attach a file of up to 2 MB."));

        await using var stream = new MemoryStream();
        await file.CopyToAsync(stream, cancellationToken);
        var bytes = stream.ToArray();
        var contentType = DetectContentType(bytes);
        if (contentType == null || !string.Equals(file.ContentType, contentType, StringComparison.OrdinalIgnoreCase))
            return StatusCode(StatusCodes.Status415UnsupportedMediaType,
                new ErrorResource("INVALID_ATTACHMENT_TYPE", "Only PNG, JPEG and PDF files are accepted."));

        var fileName = Path.GetFileName(file.FileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 120)
            return UnprocessableEntity(new ErrorResource("INVALID_ATTACHMENT_NAME", "The file name must have at most 120 characters."));

        var evidence = await _commands.Handle(new RecordFieldEvidenceCommand(incidentId, notes,
            null, actor.Id, fileName, contentType, bytes,
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()), cancellationToken);
        return Created($"/api/incidents/{incidentId}/evidence/{evidence.Id}",
            IncidentResourceAssembler.ToEvidenceResource(evidence));
    }

    /// <summary>Downloads an attachment only for a user of the incident's company.</summary>
    [HttpGet("{evidenceId}/file")]
    public async Task<IActionResult> DownloadEvidence(string incidentId, string evidenceId,
        CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetAuthenticatedUser();
        EnsureCanReadEvidence(actor);
        var incident = await GetOwnedIncidentAsync(incidentId, actor.CompanyId, cancellationToken);
        var evidence = incident.FieldEvidences.FirstOrDefault(item => item.Id == evidenceId);
        if (evidence?.FileData == null || evidence.ContentType == null || evidence.FileName == null)
            return NotFound(new ErrorResource("EVIDENCE_FILE_NOT_FOUND", "The attachment was not found."));
        return File(evidence.FileData, evidence.ContentType, evidence.FileName);
    }

    private async Task<EnvironmentalIncident> GetOwnedIncidentAsync(
        string incidentId, string companyId, CancellationToken cancellationToken)
    {
        var incident = await _queries.Handle(new GetIncidentByIdQuery(incidentId), cancellationToken);
        if (incident == null || incident.CompanyId != companyId)
            throw new IncidentsRuleException("INCIDENT_NOT_FOUND", "The incident was not found.", DomainErrorKind.NotFound);
        return incident;
    }

    private static void EnsureCanReadEvidence(User actor)
    {
        if (!actor.HasPermission(Permission.RegisterFieldEvidence) && !actor.HasPermission(Permission.ManageIncidents))
            throw new IncidentsRuleException("PERMISSION_REQUIRED", "You cannot consult field evidence.",
                DomainErrorKind.Forbidden);
    }

    private static string? DetectContentType(byte[] data)
    {
        if (data.Length >= 8 && data.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return "image/png";
        if (data.Length >= 3 && data[0] == 255 && data[1] == 216 && data[2] == 255) return "image/jpeg";
        if (data.Length >= 5 && data.AsSpan(0, 5).SequenceEqual("%PDF-"u8)) return "application/pdf";
        return null;
    }
}
