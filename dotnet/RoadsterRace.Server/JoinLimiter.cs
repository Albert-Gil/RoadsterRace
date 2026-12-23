using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadsterRace.Server
{
    /// <summary>
    /// Stops an address that guesses room codes or seat keys, as server/join-limiter.ts does: after so many wrong ones it is
    /// refused until the window clears. The address is the socket's own: no proxy stands before this server.
    /// </summary>
    internal sealed class JoinLimiter
    {
        private readonly int limit;
        private readonly TimeSpan window;
        private readonly TimeProvider time;
        private readonly Dictionary<string, List<DateTimeOffset>> wrong = new Dictionary<string, List<DateTimeOffset>>();

        public JoinLimiter(int limit, TimeSpan window, TimeProvider time) { this.limit = limit; this.window = window; this.time = time; }

        public bool Blocked(string address)
        {
            lock (wrong) { Forget(); return wrong.TryGetValue(address, out var list) && list.Count >= limit; }
        }

        public void Wrong(string address)
        {
            lock (wrong)
            {
                Forget();
                if (!wrong.TryGetValue(address, out var list)) wrong[address] = list = new List<DateTimeOffset>();
                list.Add(time.GetUtcNow());
            }
        }

        private void Forget()
        {
            var oldest = time.GetUtcNow() - window;
            foreach (var (address, list) in wrong.ToArray())
            {
                list.RemoveAll(at => at <= oldest);
                if (list.Count == 0) wrong.Remove(address);
            }
        }
    }
}
