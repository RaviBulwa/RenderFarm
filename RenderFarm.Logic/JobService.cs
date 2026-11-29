using RenderFarm.Domain;

namespace RenderFarm.Logic;

public sealed record JobInfo(RenderJob Job, int SubTaskCount, double Progress);

//Tworzenie zadan i ich przegladanie
public sealed class JobService
{
    private readonly IJobRepository _jobs;
    private readonly ISubTaskRepository _subTasks;
    private readonly IJobSplitter _splitter;

    public JobService(IJobRepository jobs, ISubTaskRepository subTasks, IJobSplitter splitter)
    {
        _jobs = jobs;
        _subTasks = subTasks;
        _splitter = splitter;
    }

    public JobInfo CreateJob(int ownerId, int frameCount, double frameTime, int priority, int requestedNodes)
    {
        if (frameCount < 1) throw new ArgumentOutOfRangeException(nameof(frameCount), "Frame count must be at least 1.");
        if (frameTime <= 0) throw new ArgumentOutOfRangeException(nameof(frameTime), "Frame time must be positive.");
        if (requestedNodes < 1) throw new ArgumentOutOfRangeException(nameof(requestedNodes), "At least one node is required.");

        var job = new RenderJob
        {
            OwnerId = ownerId,
            FrameCount = frameCount,
            FrameTime = frameTime,
            Priority = priority,
            RequestedNodes = requestedNodes,
            Status = JobStatus.Queued,
            CreatedAt = DateTime.UtcNow
        };
        _jobs.Add(job);

        foreach (var subTask in _splitter.Split(job))
        {
            subTask.JobId = job.Id;
            _subTasks.Add(subTask);
        }
        
        return ToInfo(job);
    }

    public IReadOnlyList<JobInfo> GetJobsOf(int userId)
        => _jobs.GetByOwner(userId).Select(ToInfo).ToList();

    private JobInfo ToInfo(RenderJob job)
    {
        var subTasks = _subTasks.GetByJob(job.Id);
        var progress = subTasks.Count == 0 ? 0 : subTasks.Average(s => s.Progress) * 100;
        return new JobInfo(job, subTasks.Count, progress);
    }

    public bool CancelJob(int userId, int jobId)
    {
        var job = _jobs.GetById(jobId);
        if (job == null || job.OwnerId != userId || job.IsFinished()) return false;

        job.Status = JobStatus.Cancelled;
        job.FinishedAt = DateTime.UtcNow;
        _jobs.Update(job);
        return true;   // planista zatrzyma podzadania w kolejnym obiegu petli
    }
}
