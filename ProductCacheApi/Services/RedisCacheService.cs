using StackExchange.Redis;
using System.Text.Json;

namespace ProductCacheApi.Services
{
    public class RedisCacheService : ICacheService
    {
        private readonly IDatabase _db;
        private readonly IServer _server;
        private readonly ILogger<RedisCacheService> _logger;
        private readonly TimeSpan _defaultTTL = TimeSpan.FromMinutes(10);

        public RedisCacheService(IConnectionMultiplexer mux,
                             ILogger<RedisCacheService> logger)
        {
            _db = mux.GetDatabase();
            _server = mux.GetServer(mux.GetEndPoints().First());
            _logger = logger;
        }

        public async Task<T?> GetAsync<T>(string key)
        {
            try
            {
                var val = await _db.StringGetAsync(key);
                if (val.IsNullOrEmpty) { _logger.LogDebug("Cache MISS: {Key}", key); return default; }
                _logger.LogDebug("Cache HIT: {Key}", key);
                // Fix ambiguity: explicitly use string overload
                return JsonSerializer.Deserialize<T>(val.ToString());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Redis GET failed for key {Key}", key);
                return default; // fail-open — never block the caller
            }
        }

        public async Task SetAsync<T>(string key, T value, TimeSpan? ttl = null)
        {
            try
            {
                var json = JsonSerializer.Serialize(value);
                await _db.StringSetAsync(key, json, ttl ?? _defaultTTL);
                _logger.LogDebug("Cache SET: {Key} TTL={TTL}", key, ttl ?? _defaultTTL);
            }
            catch (Exception ex) { _logger.LogError(ex, "Redis SET failed: {Key}", key); }
        }

        public async Task RemoveAsync(string key) =>
        await _db.KeyDeleteAsync(key);


        public async Task RemoveByPatternAsync(string pattern)
        {
            var keys = _server.Keys(pattern: pattern).ToArray();
            if (keys.Length > 0) await _db.KeyDeleteAsync(keys);
        }

        public async Task<bool> ExistsAsync(string key) =>
       await _db.KeyExistsAsync(key);


        public async Task<T> GetOrSetAsync<T>(string key,
       Func<Task<T>> factory, TimeSpan? ttl = null)
        {
            var cached = await GetAsync<T>(key);
            if (cached != null) return cached;
            var fresh = await factory();      // load from DB/API
            await SetAsync(key, fresh, ttl);   // populate cache
            return fresh;
        }
      
    }
}
