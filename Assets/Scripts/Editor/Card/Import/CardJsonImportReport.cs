using System.Collections.Generic;
using System.Text;

namespace ProjectFallen.Editor.Card.Import
{
    internal sealed class CardJsonImportReport
    {
        private readonly List<string> _errors = new();
        private readonly List<string> _messages = new();

        public IReadOnlyList<string> Errors => _errors;
        public bool Succeeded => _errors.Count == 0;
        public int CreatedAssetCount { get; set; }
        public int UpdatedAssetCount { get; set; }
        public int ImportedCardCount { get; set; }

        public void AddError(string message) => _errors.Add(message);
        public void AddMessage(string message) => _messages.Add(message);

        public override string ToString()
        {
            var builder = new StringBuilder();
            builder.AppendLine(
                Succeeded ? "Card JSON 작업 성공" : "Card JSON 작업 실패");
            if (Succeeded)
            {
                builder.AppendLine(
                    $"생성 {CreatedAssetCount}, 갱신 {UpdatedAssetCount}, " +
                    $"카드 {ImportedCardCount}");
            }

            for (int i = 0; i < _messages.Count; i++)
                builder.AppendLine($"- {_messages[i]}");
            for (int i = 0; i < _errors.Count; i++)
                builder.AppendLine($"[오류] {_errors[i]}");

            return builder.ToString();
        }
    }
}
