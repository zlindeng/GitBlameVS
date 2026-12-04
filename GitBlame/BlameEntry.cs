using System;

namespace GitBlameForVs.GitBlame
{
    public class BlameEntry
    {
        public const string UncommittedHashSha1 = "0000000000000000000000000000000000000000";

        public const string UncommittedHashSha256 = "0000000000000000000000000000000000000000000000000000000000000000";

        public string? CommitHash { get; set; }

        public int SourceCommitLineNumber { get; set; }

        public int CurrentFileLineNumber { get; set; }

        public int? LinesInGroup { get; set; }

        public string? Author { get; set; }

        public string? AuthorMail { get; set; }

        public DateTimeOffset AuthorTime { get; set; }

        public string? AuthorTimeZone { get; set; }

        public string? Committer { get; set; }

        public string? CommitterMail { get; set; }

        public DateTimeOffset? CommitterTime { get; set; }

        public string? CommitterTimeZone { get; set; }

        public string? Summary { get; set; }

        public string? PreviousCommitHash { get; set; }

        public string? PreviousFileName { get; set; }

        public string? SourceCommitFileName { get; set; }

        public string? SourceLineText { get; set; }

        public bool IsBoundary { get; set; }

        public bool IsUncommitted =>
            CommitHash == UncommittedHashSha1 ||
            CommitHash == UncommittedHashSha256;
    }
}
