using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace GitBlameForVs.GitBlame
{
    public class CommitMessageCache
    {
        private readonly ConcurrentDictionary<string, string?> _messagesByCommitHash = new();

        public async Task<string?> GetOrFetchAsync(string workingDir, string? commitHash)
        {
            if (commitHash == null)
                return null;

            if (_messagesByCommitHash.TryGetValue(commitHash, out var cached))
                return cached;

            var message = await Git.GetFullCommitMessageAsync(workingDir, commitHash);
            _messagesByCommitHash[commitHash] = message;
            return message;
        }
    }
}
