using RenderFarm.Domain;

namespace RenderFarm.Logic;

public sealed record JobInfo(RenderJob Job, int SubTaskCount, double Progress);
public sealed record JobDetails(JobInfo Info, IReadOnlyList<SubTask> SubTasks);

//Tworzenie zadan, ich przegladanie, anulowanie i usuwanie
public sealed class JobService
{
    //Limity walidacji (chronia przed przypadkowym zlecaniem absurdalnie duzych zadan)
    public const int MaxFrameCount = 100_000;
    public const double MaxFrameTime = 1000;
    public const int MaxPriority = 10;
    public const int MaxRequestedNodes = 100;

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
        if (frameCount is < 1 or > MaxFrameCount)
            throw new ArgumentException($"Liczba klatek musi być z zakresu 1–{MaxFrameCount}.");
        if (!(frameTime > 0) || frameTime > MaxFrameTime)
            throw new ArgumentException($"Czas klatki musi być większy od 0 i nie większy niż {MaxFrameTime}.");
        if (priority is < 0 or > MaxPriority)
            throw new ArgumentException($"Priorytet musi być z zakresu 0–{MaxPriority}.");
        if (requestedNodes is < 1 or > MaxRequestedNodes)
            throw new ArgumentException($"Liczba węzłów musi być z zakresu 1–{MaxRequestedNodes}.");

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

    public IReadOnlyList<JobInfo> GetAllJobs()
        => _jobs.GetAll().Select(ToInfo).ToList();

    //Wlasciciel widzi swoje zadanie, administrator wszystkie. Dla cudzego zadania zwracamy "nie znaleziono",
    //zeby nie ujawniac czy takie id istnieje.
    public JobDetails GetJob(User actor, int jobId)
    {
        var job = RequireAccessible(actor, jobId);
        var subTasks = _subTasks.GetByJob(job.Id).OrderBy(s => s.Id).ToList();
        return new JobDetails(ToInfo(job), subTasks);
    }

    //Wersja z Prototypu #1 (konsola): zwraca false zamiast wyjatku.
    public bool CancelJob(int userId, int jobId)
    {
        var job = _jobs.GetById(jobId);
        if (job == null || job.OwnerId != userId || job.IsFinished()) return false;

        job.Status = JobStatus.Cancelled;
        job.FinishedAt = DateTime.UtcNow;
        _jobs.Update(job);
        return true;   // planista zatrzyma podzadania w kolejnym obiegu petli
    }

    public void CancelJob(User actor, int jobId)
    {
        var job = RequireAccessible(actor, jobId);
        if (job.IsFinished())
            throw new InvalidOperationException("To zadanie jest już zakończone.");

        job.Status = JobStatus.Cancelled;
        job.FinishedAt = DateTime.UtcNow;
        _jobs.Update(job);
    }

    //Usuwanie zakonczonych zadan (z podzadaniami). Nie usuwamy dopoki planista nie zwolni wezlow -
    //inaczej wezel skonczylby prace "w prozni" i zostal zablokowany jako Busy.
    public void DeleteJob(User actor, int jobId)
    {
        var job = RequireAccessible(actor, jobId);
        if (!job.IsFinished())
            throw new InvalidOperationException("Można usunąć tylko zakończone zadanie. Najpierw je anuluj.");

        var subTasks = _subTasks.GetByJob(jobId);
        if (subTasks.Any(s => s.Status == SubTaskStatus.Assigned))
            throw new InvalidOperationException("Planista jeszcze zatrzymuje to zadanie na węzłach. Spróbuj za chwilę.");

        foreach (var subTask in subTasks)
        {
            _subTasks.Remove(subTask.Id);
        }
        _jobs.Remove(jobId);
    }

    private RenderJob RequireAccessible(User actor, int jobId)
    {
        var job = _jobs.GetById(jobId);
        if (job == null || (job.OwnerId != actor.Id && actor.Role != UserRole.Admin))
            throw new KeyNotFoundException("Nie znaleziono zadania.");
        return job;
    }

    private JobInfo ToInfo(RenderJob job)
    {
        var subTasks = _subTasks.GetByJob(job.Id);
        var progress = subTasks.Count == 0 ? 0 : subTasks.Average(s => s.Progress) * 100;
        return new JobInfo(job, subTasks.Count, progress);
    }
}
