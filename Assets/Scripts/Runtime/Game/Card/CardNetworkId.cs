using System;
using System.Security.Cryptography;
using System.Text;

namespace Runtime.Game.Card
{
    public readonly struct NetworkCardId : IEquatable<NetworkCardId>
    {
        public readonly ulong Value;

        public NetworkCardId(ulong value)
        {
            Value = value;
        }

        public bool Equals(NetworkCardId other) => Value == other.Value;
        public override bool Equals(object obj) =>
            obj is NetworkCardId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString("X16");
    }

    public static class CardNetworkIdUtility
    {
        public static NetworkCardId Create(string namespaceId)
        {
            if (string.IsNullOrWhiteSpace(namespaceId))
            {
                throw new ArgumentException(
                    "Namespace ID is required.",
                    nameof(namespaceId));
            }

            byte[] source = Encoding.UTF8.GetBytes(namespaceId);
            using SHA256 sha256 = SHA256.Create();
            byte[] hash = sha256.ComputeHash(source);

            // 바이트 순서를 고정해 모든 플랫폼에서 같은 네트워크 ID를 만듭니다.
            ulong value =
                ((ulong)hash[0] << 56) |
                ((ulong)hash[1] << 48) |
                ((ulong)hash[2] << 40) |
                ((ulong)hash[3] << 32) |
                ((ulong)hash[4] << 24) |
                ((ulong)hash[5] << 16) |
                ((ulong)hash[6] << 8) |
                hash[7];
            return new NetworkCardId(value);
        }
    }
}
