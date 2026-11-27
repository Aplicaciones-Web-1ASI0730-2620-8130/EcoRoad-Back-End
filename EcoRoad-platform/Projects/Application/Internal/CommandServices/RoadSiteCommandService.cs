using EcoRoad.Projects.Application.CommandServices;
using EcoRoad.Commercial.Application.QueryServices;
using EcoRoad.Commercial.Domain.Model.Queries;
using EcoRoad.Commercial.Domain.Model.ValueObjects;
using EcoRoad.Projects.Domain.Model;
using EcoRoad.Projects.Domain.Model.Aggregates;
using EcoRoad.Projects.Domain.Model.Commands;
using EcoRoad.Projects.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace EcoRoad.Projects.Application.Internal.CommandServices;

public class RoadSiteCommandService : IRoadSiteCommandService
{
    public async Task<RoadProject> UpdateProjectAsync(string projectId, string name, string code, string? status,
        CancellationToken cancellationToken = default)
    {
        var project = await _projects.GetByIdAsync(projectId, cancellationToken)
            ?? throw new ProjectRuleException("Road project was not found.", notFound: true);
        project.Update(name, code, status);
        await _projects.UpdateAsync(project, cancellationToken);
        return await _projects.GetByIdWithSectionsAsync(projectId, cancellationToken) ?? project;
    }

    public async Task DeleteProjectAsync(string projectId, CancellationToken cancellationToken = default)
    {
        var project = await _projects.GetByIdWithSectionsAsync(projectId, cancellationToken)
            ?? throw new ProjectRuleException("Road project was not found.", notFound: true);
        if (project.Sections.Count > 0)
            throw new ProjectRuleException("Remove the road sections before deleting the project.");
        await _projects.DeleteAsync(projectId, cancellationToken);
    }

    public async Task<WorkFront> AddWorkFrontAsync(string projectId, string sectionId, string name, string? status,
        CancellationToken cancellationToken = default)
    {
        await FindSectionAsync(projectId, sectionId, cancellationToken);
        var front = new WorkFront(sectionId, name, status);
        await _workFronts.AddAsync(front, cancellationToken);
        return front;
    }

    public async Task<WorkFront> UpdateWorkFrontAsync(string projectId, string sectionId, string frontId, string name,
        string? status, CancellationToken cancellationToken = default)
    {
        var front = await FindWorkFrontAsync(projectId, sectionId, frontId, cancellationToken);
        front.Update(name, status);
        await _workFronts.UpdateAsync(front, cancellationToken);
        return front;
    }

    public async Task DeleteWorkFrontAsync(string projectId, string sectionId, string frontId,
        CancellationToken cancellationToken = default)
    {
        await FindWorkFrontAsync(projectId, sectionId, frontId, cancellationToken);
        await _workFronts.DeleteAsync(frontId, cancellationToken);
    }

    private async Task<WorkFront> FindWorkFrontAsync(string projectId, string sectionId, string frontId,
        CancellationToken cancellationToken)
    {
        await FindSectionAsync(projectId, sectionId, cancellationToken);
        var front = await _workFronts.GetByIdAsync(frontId, cancellationToken);
        if (front == null || front.SectionId != sectionId)
            throw new ProjectRuleException("Work front was not found.", notFound: true);
        return front;
    }
    private readonly IRoadProjectRepository _projects;
    private readonly IRoadSectionRepository _sections;
    private readonly IWorkFrontRepository _workFronts;
    private readonly ILogger<RoadSiteCommandService> _logger;
    private readonly ISubscriptionQueryService _subscriptions;

    public RoadSiteCommandService(
        IRoadProjectRepository projects,
        IRoadSectionRepository sections,
        IWorkFrontRepository workFronts,
        ILogger<RoadSiteCommandService> logger,
        ISubscriptionQueryService subscriptions)
    {
        _projects = projects;
        _sections = sections;
        _workFronts = workFronts;
        _logger = logger;
        _subscriptions = subscriptions;
    }

    public async Task<RoadProject> Handle(
        RegisterRoadProjectCommand command,
        CancellationToken cancellationToken = default)
    {
        var subscription = await _subscriptions.Handle(
            new GetSubscriptionViewQuery(command.CompanyId), cancellationToken);
        if (subscription == null)
        {
            throw new ProjectRuleException("Company account was not found.", notFound: true);
        }

        if (!subscription.HasPlatformAccess || subscription.Status != SubscriptionStatus.Active ||
            subscription.CurrentPeriodEnd <= DateTime.UtcNow)
        {
            throw new ProjectRuleException("An active company subscription is required to register a road project.");
        }

        var project = new RoadProject(command.CompanyId, command.Name, command.Code, command.Status);

        foreach (var sectionRegistration in command.Sections ?? Array.Empty<RoadSectionRegistration>())
        {
            var section = new RoadSection(
                project.Id,
                sectionRegistration.Name,
                sectionRegistration.StartKilometer,
                sectionRegistration.EndKilometer);

            foreach (var workFrontRegistration in sectionRegistration.WorkFronts ?? Array.Empty<WorkFrontRegistration>())
            {
                section.WorkFronts.Add(new WorkFront(
                    section.Id,
                    workFrontRegistration.Name,
                    workFrontRegistration.Status));
            }

            project.Sections.Add(section);
        }

        await _projects.AddAsync(project, cancellationToken);
        _logger.LogInformation("Road project {ProjectId} registered.", project.Id);
        return project;
    }

    public async Task<RoadSection> Handle(
        ConfigureRoadSectionCommand command,
        CancellationToken cancellationToken = default)
    {
        var project = await _projects.GetByIdAsync(command.ProjectId, cancellationToken);
        if (project == null)
        {
            throw new ProjectRuleException("Road project was not found.", notFound: true);
        }

        var section = new RoadSection(
            project.Id,
            command.Name,
            command.StartKilometer,
            command.EndKilometer);

        await _sections.AddAsync(section, cancellationToken);
        _logger.LogInformation(
            "Road section {SectionId} configured for project {ProjectId}.",
            section.Id,
            project.Id);
        return section;
    }

    public async Task<WorkFront> Handle(
        RegisterWorkFrontCommand command,
        CancellationToken cancellationToken = default)
    {
        var section = await _sections.GetByIdAsync(command.SectionId, cancellationToken);
        if (section == null)
        {
            throw new ProjectRuleException("Road section was not found.", notFound: true);
        }

        var workFront = new WorkFront(section.Id, command.Name, command.Status);
        await _workFronts.AddAsync(workFront, cancellationToken);
        _logger.LogInformation(
            "Work front {WorkFrontId} registered for section {SectionId}.",
            workFront.Id,
            section.Id);
        return workFront;
    }

    public async Task<RoadSection> Handle(
        UpdateRoadSectionCommand command,
        CancellationToken cancellationToken = default)
    {
        var section = await FindSectionAsync(command.ProjectId, command.SectionId, cancellationToken);
        section.Update(command.Name, command.StartKilometer, command.EndKilometer);
        await _sections.UpdateAsync(section, cancellationToken);
        _logger.LogInformation(
            "Road section {SectionId} updated for project {ProjectId}.",
            section.Id,
            command.ProjectId);
        return section;
    }

    public async Task Handle(
        DeleteRoadSectionCommand command,
        CancellationToken cancellationToken = default)
    {
        var section = await FindSectionAsync(command.ProjectId, command.SectionId, cancellationToken);
        if (section.WorkFronts.Count > 0)
        {
            throw new ProjectRuleException("Road section cannot be deleted while it has work fronts.");
        }

        await _sections.DeleteAsync(section.Id, cancellationToken);
        _logger.LogInformation(
            "Road section {SectionId} deleted from project {ProjectId}.",
            section.Id,
            command.ProjectId);
    }

    private async Task<RoadSection> FindSectionAsync(
        string projectId,
        string sectionId,
        CancellationToken cancellationToken)
    {
        var section = await _sections.GetByIdWithWorkFrontsAsync(sectionId, cancellationToken);
        if (section == null || section.ProjectId != projectId)
        {
            throw new ProjectRuleException("Road section was not found.", notFound: true);
        }

        return section;
    }
}
