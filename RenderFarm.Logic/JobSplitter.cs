using RenderFarm.Domain;

namespace RenderFarm.Logic;
//Strategia podzialu zadania. Poki co zdefiniowana tylko jedna naiwna
public interface IJobSplitter
{
    IReadOnlyList<SubTask> Split(RenderJob job);
}

//Dzieli zadania na ilosc wezlow podanej przez uzytkownika. kazdy wezel otrzymuje
//tyle samo klatek niezaleznie od parametrow
public sealed class EvenJobSplitter : IJobSplitter
{
    public IReadOnlyList<SubTask> Split(RenderJob job)
    {
        var parts = Math.Clamp(job.RequestedNodes, 1, job.FrameCount);
        var baseSize = job.FrameCount / parts;
        var extra = job.FrameCount % parts;

        var result = new List<SubTask>();
        var nextFrame = 1;
        for (var i = 0; i < parts; i++)
        {
            var size = baseSize + (i < extra ? 1 : 0);
            result.Add(new SubTask
            {
                FirstFrame = nextFrame,
                LastFrame = nextFrame + size - 1,
                Status = SubTaskStatus.Pending
            });
            nextFrame += size;
        }
        return result;
    }
}
