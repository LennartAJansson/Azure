namespace Flasher.Domain.Abstract;
using System.Threading.Tasks;

using BuildNotifier.Contracts;

using Refit;

internal interface IAzureDevops
{
  [Get("/git/repositories/{repositoryId}/commits/{commitId}?api-version=7.2-preview.1")]
  Task<AzureDevopsCommit> GetCommit(string repositoryId, string commitId);
}
