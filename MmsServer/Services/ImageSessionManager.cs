using System.Collections.Concurrent;
using MmsServer.Models;

namespace MmsServer.Services
{
    public class ImageSessionManager
    {
        // Čuvamo stanje isključivo kao sirove RGB piksele u radnoj memoriji.
        private readonly ConcurrentDictionary<string, SessionImage> _sessions = new ConcurrentDictionary<string, SessionImage>();

        public string CreateSession(SessionImage image)
        {
            string sessionId = Guid.NewGuid().ToString();
            _sessions[sessionId] = image;
            return sessionId;
        }

        public SessionImage GetImage(string sessionId)
        {
            if (_sessions.TryGetValue(sessionId, out var image))
            {
                return image;
            }
            throw new KeyNotFoundException($"Sesija sa ID-em {sessionId} nije pronađena.");
        }

        public void UpdateImage(string sessionId, SessionImage image)
        {
            if (!_sessions.ContainsKey(sessionId))
            {
                throw new KeyNotFoundException($"Sesija sa ID-em {sessionId} nije pronađena.");
            }
            _sessions[sessionId] = image;
        }
        
        public void RemoveSession(string sessionId)
        {
            _sessions.TryRemove(sessionId, out _);
        }
    }
}
