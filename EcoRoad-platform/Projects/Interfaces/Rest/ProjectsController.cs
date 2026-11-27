using EcoRoad.Projects.Application.CommandServices;
using EcoRoad.Projects.Application.QueryServices;
using EcoRoad.Projects.Domain.Model;
using EcoRoad.Projects.Domain.Model.Commands;
using EcoRoad.Projects.Domain.Model.Queries;
using EcoRoad.Projects.Interfaces.Rest.Resources;
using EcoRoad.Projects.Interfaces.Rest.Transform;
using EcoRoad.Iam.Domain.Model.ValueObjects;
using EcoRoad.Iam.Infrastructure.Pipeline.Middleware.Attributes;
using EcoRoad.Iam.Infrastructure.Pipeline.Middleware.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace EcoRoad.Projects.Interfaces.Rest;

[ApiController]
[Route("api/projects")]
[Authorize(Permission.ViewProjects)]
public class ProjectsController : ControllerBase
{
    private readonly IRoadSiteCommandService _commands;
    private readonly IRoadSiteQueryService _queries;

    public ProjectsController(IRoadSiteCommandService commands, IRoadSiteQueryService queries)
    {
        _commands = commands;
        _queries = queries;
    }

    [HttpGet]
    public async Task<IActionResult> GetProjects(CancellationToken cancellationToken)
    {
        var companyId = HttpContext.GetAuthenticatedUser().CompanyId;
        var projects = (await _queries.Handle(new GetAllRoadProjectsQuery(), cancellationToken))
            .Where(project => project.CompanyId == companyId);
        return Ok(RoadProjectResourceFromEntityAssembler.ToResourcesFromEntities(projects));
    }

    [HttpGet("{projectId}")]
    public async Task<IActionResult> GetProject(string projectId, CancellationToken cancellationToken)
    {
        var project = await _queries.Handle(new GetRoadProjectByIdQuery(projectId), cancellationToken);
        if (project == null || project.CompanyId != HttpContext.GetAuthenticatedUser().CompanyId)
        {
            return NotFound(new { message = "Road project was not found." });
        }

        return Ok(RoadProjectResourceFromEntityAssembler.ToResourceFromEntity(project));
    }

    [HttpPost]
    [Authorize(Permission.ManageProjects)]
    public async Task<IActionResult> RegisterProject(
        [FromBody] RegisterRoadProjectResource resource,
        CancellationToken cancellationToken)
    {
        try
        {
            var command = RegisterRoadProjectCommandFromResourceAssembler.ToCommandFromResource(
                resource with { CompanyId = HttpContext.GetAuthenticatedUser().CompanyId });
            var project = await _commands.Handle(command, cancellationToken);
            var body = RoadProjectResourceFromEntityAssembler.ToResourceFromEntity(project);
            return CreatedAtAction(nameof(GetProject), new { projectId = project.Id }, body);
        }
        catch (ProjectRuleException exception)
        {
            return MapRuleException(exception);
        }
    }

    [HttpPut("{projectId}")]
    [Authorize(Permission.ManageProjects)]
    public async Task<IActionResult> UpdateProject(string projectId, [FromBody] UpdateRoadProjectResource resource,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await IsOwnProjectAsync(projectId, cancellationToken)) return NotFound();
            var project = await _commands.UpdateProjectAsync(projectId, resource.Name, resource.Code,
                resource.Status, cancellationToken);
            return Ok(RoadProjectResourceFromEntityAssembler.ToResourceFromEntity(project));
        }
        catch (ProjectRuleException exception)
        {
            return MapRuleException(exception);
        }
    }

    [HttpDelete("{projectId}")]
    [Authorize(Permission.ManageProjects)]
    public async Task<IActionResult> DeleteProject(string projectId, CancellationToken cancellationToken)
    {
        try
        {
            if (!await IsOwnProjectAsync(projectId, cancellationToken)) return NotFound();
            await _commands.DeleteProjectAsync(projectId, cancellationToken);
            return NoContent();
        }
        catch (ProjectRuleException exception)
        {
            return MapRuleException(exception);
        }
    }

    [HttpPost("{projectId}/sections")]
    [Authorize(Permission.ManageProjects)]
    public async Task<IActionResult> ConfigureSection(
        string projectId,
        [FromBody] ConfigureRoadSectionResource resource,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await IsOwnProjectAsync(projectId, cancellationToken)) return NotFound();
            var command = ConfigureRoadSectionCommandFromResourceAssembler.ToCommandFromResource(projectId, resource);
            var section = await _commands.Handle(command, cancellationToken);
            return Created(
                $"/api/projects/{projectId}/sections/{section.Id}",
                RoadProjectResourceFromEntityAssembler.ToSectionResource(section));
        }
        catch (ProjectRuleException exception)
        {
            return MapRuleException(exception);
        }
    }

    [HttpPost("{projectId}/sections/{sectionId}/fronts")]
    [Authorize(Permission.ManageProjects)]
    public async Task<IActionResult> AddWorkFront(string projectId, string sectionId,
        [FromBody] RegisterWorkFrontResource resource, CancellationToken cancellationToken)
    {
        try
        {
            if (!await IsOwnProjectAsync(projectId, cancellationToken)) return NotFound();
            var front = await _commands.AddWorkFrontAsync(projectId, sectionId, resource.Name,
                resource.Status, cancellationToken);
            return Created($"/api/projects/{projectId}/sections/{sectionId}/fronts/{front.Id}",
                new WorkFrontResource(front.Id, front.Name, front.Status));
        }
        catch (ProjectRuleException exception) { return MapRuleException(exception); }
    }

    [HttpPut("{projectId}/sections/{sectionId}/fronts/{frontId}")]
    [Authorize(Permission.ManageProjects)]
    public async Task<IActionResult> UpdateWorkFront(string projectId, string sectionId, string frontId,
        [FromBody] UpdateWorkFrontResource resource, CancellationToken cancellationToken)
    {
        try
        {
            if (!await IsOwnProjectAsync(projectId, cancellationToken)) return NotFound();
            var front = await _commands.UpdateWorkFrontAsync(projectId, sectionId, frontId, resource.Name,
                resource.Status, cancellationToken);
            return Ok(new WorkFrontResource(front.Id, front.Name, front.Status));
        }
        catch (ProjectRuleException exception) { return MapRuleException(exception); }
    }

    [HttpDelete("{projectId}/sections/{sectionId}/fronts/{frontId}")]
    [Authorize(Permission.ManageProjects)]
    public async Task<IActionResult> DeleteWorkFront(string projectId, string sectionId, string frontId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await IsOwnProjectAsync(projectId, cancellationToken)) return NotFound();
            await _commands.DeleteWorkFrontAsync(projectId, sectionId, frontId, cancellationToken);
            return NoContent();
        }
        catch (ProjectRuleException exception) { return MapRuleException(exception); }
    }

    [HttpPut("{projectId}/sections/{sectionId}")]
    [Authorize(Permission.ManageProjects)]
    public async Task<IActionResult> UpdateSection(
        string projectId,
        string sectionId,
        [FromBody] ConfigureRoadSectionResource resource,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await IsOwnProjectAsync(projectId, cancellationToken)) return NotFound();
            var command = ConfigureRoadSectionCommandFromResourceAssembler.ToUpdateCommandFromResource(
                projectId,
                sectionId,
                resource);
            var section = await _commands.Handle(command, cancellationToken);
            return Ok(RoadProjectResourceFromEntityAssembler.ToSectionResource(section));
        }
        catch (ProjectRuleException exception)
        {
            return MapRuleException(exception);
        }
    }

    [HttpDelete("{projectId}/sections/{sectionId}")]
    [Authorize(Permission.ManageProjects)]
    public async Task<IActionResult> DeleteSection(
        string projectId,
        string sectionId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await IsOwnProjectAsync(projectId, cancellationToken)) return NotFound();
            await _commands.Handle(new DeleteRoadSectionCommand(projectId, sectionId), cancellationToken);
            return NoContent();
        }
        catch (ProjectRuleException exception)
        {
            return MapRuleException(exception);
        }
    }

    private async Task<bool> IsOwnProjectAsync(string projectId, CancellationToken cancellationToken)
    {
        var project = await _queries.Handle(new GetRoadProjectByIdQuery(projectId), cancellationToken);
        return project != null && project.CompanyId == HttpContext.GetAuthenticatedUser().CompanyId;
    }

    private IActionResult MapRuleException(ProjectRuleException exception)
    {
        if (exception.NotFound)
        {
            return NotFound(new { message = exception.Message });
        }

        return BadRequest(new { message = exception.Message });
    }
}
