namespace BuildNotifier.Domain.Contracts;

//public record BuildNotification();


public class BuildNotification
{
  public required string id { get; set; }
  public required string eventType { get; set; }
  public required string publisherId { get; set; }
  public required Message message { get; set; }
  public required Detailedmessage detailedMessage { get; set; }
  public required Resource resource { get; set; }
  public required string resourceVersion { get; set; }
  public required Resourcecontainers resourceContainers { get; set; }
  public DateTime createdDate { get; set; }
}

public class Message
{
  public required string text { get; set; }
  public required string html { get; set; }
  public required string markdown { get; set; }
}

public class Detailedmessage
{
  public required string text { get; set; }
  public required string html { get; set; }
  public required string markdown { get; set; }
}

public class Resource
{
  public required _Links _links { get; set; }
  public int id { get; set; }
  public required string buildNumber { get; set; }
  public required string status { get; set; }
  public required string result { get; set; }
  public DateTime queueTime { get; set; }
  public DateTime startTime { get; set; }
  public DateTime finishTime { get; set; }
  public required string url { get; set; }
  public required Definition definition { get; set; }
  public required string uri { get; set; }
  public required string sourceBranch { get; set; }
  public required string sourceVersion { get; set; }
  public required Queue queue { get; set; }
  public required string priority { get; set; }
  public required string reason { get; set; }
  public required Requestedfor requestedFor { get; set; }
  public required Requestedby requestedBy { get; set; }
  public DateTime lastChangedDate { get; set; }
  public required Lastchangedby lastChangedBy { get; set; }
  public required Orchestrationplan orchestrationPlan { get; set; }
  public required Logs logs { get; set; }
  public required Repository repository { get; set; }
  public required object triggeredByBuild { get; set; }
  public bool appendCommitMessageToRunName { get; set; }
}

public class _Links
{
  public required Web web { get; set; }
}

public class Web
{
  public required string href { get; set; }
}

public class Definition
{
  public int id { get; set; }
  public required string name { get; set; }
  public required string url { get; set; }
  public required string type { get; set; }
  public required string queueStatus { get; set; }
  public int revision { get; set; }
  public required Project project { get; set; }
}

public class Project
{
  public required string id { get; set; }
  public required string name { get; set; }
  public required string url { get; set; }
  public required string state { get; set; }
  public required string visibility { get; set; }
  public DateTime lastUpdateTime { get; set; }
}

public class Queue
{
  public int id { get; set; }
  public required string name { get; set; }
  public required object pool { get; set; }
}

public class Requestedfor
{
  public required string displayName { get; set; }
  public required string url { get; set; }
  public required string id { get; set; }
  public required string uniqueName { get; set; }
  public required string imageUrl { get; set; }
}

public class Requestedby
{
  public required string displayName { get; set; }
  public required string url { get; set; }
  public required string id { get; set; }
  public required string uniqueName { get; set; }
  public required string imageUrl { get; set; }
  public bool isContainer { get; set; }
}

public class Lastchangedby
{
  public required string displayName { get; set; }
  public required string url { get; set; }
  public required string id { get; set; }
  public required string uniqueName { get; set; }
  public required string imageUrl { get; set; }
  public bool isContainer { get; set; }
}

public class Orchestrationplan
{
  public required string planId { get; set; }
}

public class Logs
{
  public int id { get; set; }
  public required string type { get; set; }
  public required string url { get; set; }
}

public class Repository
{
  public required string id { get; set; }
  public required string type { get; set; }
  public required string name { get; set; }
  public required string url { get; set; }
  public required object clean { get; set; }
  public bool checkoutSubmodules { get; set; }
}

public class Resourcecontainers
{
  public required Collection collection { get; set; }
  public required Account account { get; set; }
  public required Project1 project { get; set; }
}

public class Collection
{
  public required string id { get; set; }
}

public class Account
{
  public required string id { get; set; }
}

public class Project1
{
  public required string id { get; set; }
}
