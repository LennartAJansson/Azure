namespace BuildNotifier.Contracts;
using System;


public class AzureDevopsCommit
{
  public required string treeId { get; set; }
  public required string commitId { get; set; }
  public required Author author { get; set; }
  public required Committer committer { get; set; }
  public required string comment { get; set; }
  public required string[] parents { get; set; }
  public required string url { get; set; }
  public required string remoteUrl { get; set; }
  public required _Links _links { get; set; }
  public required Push push { get; set; }
}

public class Author
{
  public required string name { get; set; }
  public required string email { get; set; }
  public DateTime date { get; set; }
  public required string imageUrl { get; set; }
}

public class Committer
{
  public required string name { get; set; }
  public required string email { get; set; }
  public DateTime date { get; set; }
  public required string imageUrl { get; set; }
}

public class _Links
{
  public required Self self { get; set; }
  public required Repository repository { get; set; }
  public required Web web { get; set; }
  public required Changes changes { get; set; }
}

public class Self
{
  public required string href { get; set; }
}

public class Repository
{
  public required string href { get; set; }
}

public class Web
{
  public required string href { get; set; }
}

public class Changes
{
  public required string href { get; set; }
}

public class Push
{
  public required Pushedby pushedBy { get; set; }
  public int pushId { get; set; }
  public DateTime date { get; set; }
}

public class Pushedby
{
  public required string displayName { get; set; }
  public required string url { get; set; }
  public required _Links1 _links { get; set; }
  public required string id { get; set; }
  public required string uniqueName { get; set; }
  public required string imageUrl { get; set; }
  public required string descriptor { get; set; }
}

public class _Links1
{
  public required Avatar avatar { get; set; }
}

public class Avatar
{
  public required string href { get; set; }
}
