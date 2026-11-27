namespace RenderFarm.Domain;

public enum UserRole { User, Admin }

//Definicja statusow zadania.
public enum JobStatus { Queued, Running, Completed, Aborted, Cancelled }

public enum SubTaskStatus { Pending, Assigned, Completed, Cancelled }

//Definicja stanow wezla
public enum NodeState { Idle, Busy, Dead }
