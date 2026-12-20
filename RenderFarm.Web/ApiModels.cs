using RenderFarm.Domain;
using RenderFarm.Logic;

namespace RenderFarm.Web;

//Zadania HTTP
public sealed record LoginRequest(string? Username, string? Password);
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);
public sealed record CreateJobRequest(int FrameCount, double FrameTime, int Priority, int RequestedNodes);
public sealed record SpawnNodesRequest(int Count, double Power);
public sealed record DelayRequest(double DelaySeconds);
public sealed record CreateUserRequest(string? Username, string? Password, UserRole Role);
public sealed record UpdateUserRequest(string? Password, UserRole? Role);

//Odpowiedzi HTTP (nigdy nie zwracamy encji User - zawieralaby PasswordHash)
public sealed record ErrorBody(string Error);
public sealed record UserDto(int Id, string Username, UserRole Role);
public sealed record UserListItemDto(int Id, string Username, UserRole Role, int JobCount);

public sealed record JobDto(
    int Id, int OwnerId, string OwnerName, JobStatus Status, int Priority, int FrameCount, double FrameTime,
    int RequestedNodes, DateTime CreatedAt, DateTime? StartedAt, DateTime? FinishedAt, int SubTaskCount, double Progress);

public sealed record SubTaskDto(
    int Id, int FirstFrame, int LastFrame, SubTaskStatus Status, int Attempts, int? AssignedNodeId,
    double Progress, string? Result);

public sealed record JobDetailsDto(JobDto Job, IReadOnlyList<SubTaskDto> SubTasks);

public sealed record NodeDto(int Id, NodeState State, double Power, DateTime LastSeen, int? JobId, int? SubTaskId);

public static class Mapping
{
    public static JobDto ToDto(JobInfo info, IReadOnlyDictionary<int, string> ownerNames)
    {
        var j = info.Job;
        return new JobDto(
            j.Id, j.OwnerId, ownerNames.TryGetValue(j.OwnerId, out var name) ? name : "?", j.Status, j.Priority,
            j.FrameCount, j.FrameTime, j.RequestedNodes, j.CreatedAt, j.StartedAt, j.FinishedAt,
            info.SubTaskCount, Math.Round(info.Progress, 1));
    }

    public static SubTaskDto ToDto(SubTask s)
        => new(s.Id, s.FirstFrame, s.LastFrame, s.Status, s.Attempts, s.AssignedNodeId,
               Math.Round(s.Progress * 100, 1), s.Result);

    public static NodeDto ToDto(NodeInfo i)
        => new(i.Node.Id, i.Node.State, i.Node.Spec.Power, i.Node.LastSeen, i.JobId, i.Node.CurrentSubTaskId);

    public static UserDto ToDto(User u) => new(u.Id, u.Username, u.Role);
}
