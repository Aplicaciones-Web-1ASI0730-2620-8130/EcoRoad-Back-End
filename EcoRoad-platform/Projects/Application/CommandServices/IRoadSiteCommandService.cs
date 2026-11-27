using EcoRoad.Projects.Domain.Model.Aggregates;
using EcoRoad.Projects.Domain.Model.Commands;

namespace EcoRoad.Projects.Application.CommandServices;

public interface IRoadSiteCommandService
{
    Task<RoadProject> UpdateProjectAsync(string projectId, string name, string code, string? status,
        CancellationToken cancellationToken = default);

    Task DeleteProjectAsync(string projectId, CancellationToken cancellationToken = default);

    Task<WorkFront> AddWorkFrontAsync(string projectId, string sectionId, string name, string? status,
        CancellationToken cancellationToken = default);

    Task<WorkFront> UpdateWorkFrontAsync(string projectId, string sectionId, string frontId, string name,
        string? status, CancellationToken cancellationToken = default);

    Task DeleteWorkFrontAsync(string projectId, string sectionId, string frontId,
        CancellationToken cancellationToken = default);
    Task<RoadProject> Handle(RegisterRoadProjectCommand command, CancellationToken cancellationToken = default);

    Task<RoadSection> Handle(ConfigureRoadSectionCommand command, CancellationToken cancellationToken = default);

    Task<WorkFront> Handle(RegisterWorkFrontCommand command, CancellationToken cancellationToken = default);

    Task<RoadSection> Handle(UpdateRoadSectionCommand command, CancellationToken cancellationToken = default);

    Task Handle(DeleteRoadSectionCommand command, CancellationToken cancellationToken = default);
}
