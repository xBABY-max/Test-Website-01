using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Xml;

namespace TechPulseLK
{
    public class UserRecord
    {
        public string id { get; set; }
        public string username { get; set; }
        public string usernameLower { get; set; }
        public string email { get; set; }
        public string emailLower { get; set; }
        public string passwordHash { get; set; }
        public string salt { get; set; }
        public string provider { get; set; }
        public string googleSub { get; set; }
        public string role { get; set; }
        public string avatarColor { get; set; }
        public string createdAt { get; set; }
        public string lastLoginAt { get; set; }
        public int highScore { get; set; }
        public int gamesPlayed { get; set; }
    }

    public class SessionRecord
    {
        public string tokenHash { get; set; }
        public string userId { get; set; }
        public string createdAt { get; set; }
        public string expiresAt { get; set; }
        public string lastSeenAt { get; set; }
    }

    public class NewsItem
    {
        public string id { get; set; }
        public string title { get; set; }
        public string summary { get; set; }
        public string url { get; set; }
        public string source { get; set; }
        public string region { get; set; }
        public string category { get; set; }
        public string publishedAt { get; set; }
        public bool isPinned { get; set; }
        public bool isAutoFetched { get; set; }
        public string createdAt { get; set; }
    }

    public class KnowledgeArticle
    {
        public string id { get; set; }
        public string title { get; set; }
        public string category { get; set; }
        public string difficulty { get; set; }
        public string readTime { get; set; }
        public string summary { get; set; }
        public string content { get; set; }
        public List<string> tags { get; set; }
        public string author { get; set; }
        public string createdAt { get; set; }
        public string updatedAt { get; set; }
    }

    public class SiteConfig
    {
        public string siteName { get; set; }
        public string tagline { get; set; }
        public string announcement { get; set; }
        public string heroBadge { get; set; }
        public string heroTitle { get; set; }
        public string heroSubtitle { get; set; }
        public string googleClientId { get; set; }
        public int autoUpdateHours { get; set; }
        public string lastNewsSyncAt { get; set; }
        public string nextNewsSyncAt { get; set; }
        public string hmacSecret { get; set; }
    }

    public class DbData
    {
        public List<UserRecord> users { get; set; }
        public List<SessionRecord> sessions { get; set; }
        public List<NewsItem> news { get; set; }
        public List<KnowledgeArticle> knowledge { get; set; }
        public SiteConfig siteConfig { get; set; }
    }

    public static class CryptoHelper
    {
        private static readonly RNGCryptoServiceProvider Rng = new RNGCryptoServiceProvider();

        public static string GenerateRandomHex(int bytesLen)
        {
            byte[] buf = new byte[bytesLen];
            Rng.GetBytes(buf);
            StringBuilder sb = new StringBuilder(bytesLen * 2);
            for (int i = 0; i < buf.Length; i++)
            {
                sb.Append(buf[i].ToString("x2"));
            }
            return sb.ToString();
        }

        public static string HashPassword(string password, string saltHex)
        {
            byte[] saltBytes = Encoding.UTF8.GetBytes(saltHex);
            using (Rfc2898DeriveBytes pbkdf2 = new Rfc2898DeriveBytes(password, saltBytes, 50000))
            {
                byte[] hash = pbkdf2.GetBytes(32);
                return Convert.ToBase64String(hash);
            }
        }

        public static string Sha256Hex(string input)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                StringBuilder sb = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++)
                {
                    sb.Append(bytes[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        public static string ComputeHmac(string data, string secret)
        {
            using (HMACSHA256 hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret)))
            {
                byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
                return Convert.ToBase64String(hash).Replace("+", "-").Replace("/", "_").TrimEnd('=');
            }
        }

        public static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }

    public class BotGuard
    {
        private readonly object _lock = new object();
        private readonly Dictionary<string, DateTime> _usedNonces = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, List<DateTime>> _rateMap = new Dictionary<string, List<DateTime>>();
        private readonly Random _rand = new Random();

        public bool CheckRateLimit(string ip, int maxRequests, int windowSeconds)
        {
            lock (_lock)
            {
                DateTime now = DateTime.UtcNow;
                List<DateTime> list;
                if (!_rateMap.TryGetValue(ip, out list))
                {
                    list = new List<DateTime>();
                    _rateMap[ip] = list;
                }
                list.RemoveAll(delegate(DateTime t) { return (now - t).TotalSeconds > windowSeconds; });
                if (list.Count >= maxRequests) return false;
                list.Add(now);
                return true;
            }
        }

        public Dictionary<string, object> CreateChallenge(string secret)
        {
            int a, b, answer;
            string op;
            lock (_lock)
            {
                a = _rand.Next(2, 16);
                b = _rand.Next(2, 14);
                int mode = _rand.Next(0, 2);
                if (mode == 0)
                {
                    op = "+";
                    answer = a + b;
                }
                else
                {
                    if (a < b) { int tmp = a; a = b; b = tmp; }
                    op = "-";
                    answer = a - b;
                }
            }

            string nonce = CryptoHelper.GenerateRandomHex(12);
            long issuedUnix = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string answerHash = CryptoHelper.Sha256Hex(nonce + ":" + answer.ToString());
            string payload = nonce + "|" + issuedUnix.ToString() + "|" + answerHash;
            string sig = CryptoHelper.ComputeHmac(payload, secret);
            string token = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload + "|" + sig));

            Dictionary<string, object> result = new Dictionary<string, object>();
            result["challengeToken"] = token;
            result["question"] = string.Format("Compute: {0} {1} {2} = ?", a, op, b);
            result["a"] = a;
            result["b"] = b;
            result["op"] = op;
            return result;
        }

        public bool VerifyChallenge(string token, string userAnswer, string honeypot, bool sliderPassed, string secret, out string error)
        {
            error = null;
            if (!string.IsNullOrEmpty(honeypot))
            {
                error = "Bot activity detected (honeypot triggered).";
                return false;
            }
            if (!sliderPassed)
            {
                error = "Please slide the TechShield human verification bar.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(userAnswer))
            {
                error = "Please complete the human verification check.";
                return false;
            }

            try
            {
                string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(token));
                string[] parts = decoded.Split('|');
                if (parts.Length != 4)
                {
                    error = "Invalid verification token.";
                    return false;
                }

                string nonce = parts[0];
                long issuedMs = long.Parse(parts[1]);
                string expectedHash = parts[2];
                string sig = parts[3];

                string payload = nonce + "|" + issuedMs.ToString() + "|" + expectedHash;
                string expectedSig = CryptoHelper.ComputeHmac(payload, secret);
                if (!CryptoHelper.FixedTimeEquals(sig, expectedSig))
                {
                    error = "Verification signature mismatch.";
                    return false;
                }

                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                if (nowMs - issuedMs < 500)
                {
                    error = "Submission was too fast. Please verify manually.";
                    return false;
                }
                if (nowMs - issuedMs > 600000)
                {
                    error = "Verification challenge expired. Please refresh the check.";
                    return false;
                }

                string cleaned = userAnswer.Trim();
                string providedHash = CryptoHelper.Sha256Hex(nonce + ":" + cleaned);
                if (!CryptoHelper.FixedTimeEquals(providedHash, expectedHash))
                {
                    error = "Incorrect verification answer. Please try again.";
                    return false;
                }

                lock (_lock)
                {
                    DateTime cutoff = DateTime.UtcNow.AddMinutes(-15);
                    List<string> stale = new List<string>();
                    foreach (KeyValuePair<string, DateTime> kv in _usedNonces)
                    {
                        if (kv.Value < cutoff) stale.Add(kv.Key);
                    }
                    foreach (string s in stale) _usedNonces.Remove(s);

                    if (_usedNonces.ContainsKey(nonce))
                    {
                        error = "Verification challenge already used. Refreshing challenge.";
                        return false;
                    }
                    _usedNonces[nonce] = DateTime.UtcNow;
                }

                return true;
            }
            catch
            {
                error = "Malformed verification token.";
                return false;
            }
        }
    }

    public class DatabaseStore
    {
        private readonly string _dbPath;
        private readonly ReaderWriterLockSlim _rwLock = new ReaderWriterLockSlim();
        private readonly JavaScriptSerializer _json;
        private DbData _data;

        public DatabaseStore(string dbPath)
        {
            _dbPath = dbPath;
            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = 32 * 1024 * 1024;
            LoadOrSeed();
        }

        private void LoadOrSeed()
        {
            string dir = Path.GetDirectoryName(_dbPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            if (File.Exists(_dbPath))
            {
                try
                {
                    string raw = File.ReadAllText(_dbPath, Encoding.UTF8);
                    _data = _json.Deserialize<DbData>(raw);
                }
                catch
                {
                    _data = null;
                }
            }

            if (_data == null)
            {
                _data = CreateSeedData();
                SaveInternal();
            }
            else
            {
                if (_data.users == null) _data.users = new List<UserRecord>();
                if (_data.sessions == null) _data.sessions = new List<SessionRecord>();
                if (_data.news == null) _data.news = new List<NewsItem>();
                if (_data.knowledge == null) _data.knowledge = new List<KnowledgeArticle>();
                if (_data.siteConfig == null) _data.siteConfig = CreateSeedConfig();
                if (string.IsNullOrEmpty(_data.siteConfig.hmacSecret))
                {
                    _data.siteConfig.hmacSecret = CryptoHelper.GenerateRandomHex(32);
                    SaveInternal();
                }
            }
        }

        private SiteConfig CreateSeedConfig()
        {
            SiteConfig cfg = new SiteConfig();
            cfg.siteName = "TechPulse LK";
            cfg.tagline = "Sri Lanka & Global Tech Knowledge Hub";
            cfg.announcement = "Daily Auto-Sync Active: Tracking Sri Lankan tech releases & global breakthroughs in real time.";
            cfg.heroBadge = "LIVE TECH INTELLIGENCE • SRI LANKA & GLOBAL";
            cfg.heroTitle = "Master Tomorrow's Tech, Today.";
            cfg.heroSubtitle = "Explore daily auto-updated tech releases from Sri Lanka and around the world, learn deep engineering concepts, and defend the neural grid.";
            cfg.googleClientId = "";
            cfg.autoUpdateHours = 24;
            cfg.lastNewsSyncAt = "";
            cfg.nextNewsSyncAt = DateTime.UtcNow.AddHours(24).ToString("o");
            cfg.hmacSecret = CryptoHelper.GenerateRandomHex(32);
            return cfg;
        }

        private DbData CreateSeedData()
        {
            DbData db = new DbData();
            db.siteConfig = CreateSeedConfig();
            db.users = new List<UserRecord>();
            db.sessions = new List<SessionRecord>();
            db.news = new List<NewsItem>();
            db.knowledge = new List<KnowledgeArticle>();

            string adminSalt = CryptoHelper.GenerateRandomHex(16);
            UserRecord admin = new UserRecord();
            admin.id = "usr_admin_001";
            admin.username = "admin_lk";
            admin.usernameLower = "admin_lk";
            admin.email = "admin@techpulselk.dev";
            admin.emailLower = "admin@techpulselk.dev";
            admin.salt = adminSalt;
            admin.passwordHash = CryptoHelper.HashPassword("Admin@TechLK2026", adminSalt);
            admin.provider = "email";
            admin.googleSub = "";
            admin.role = "admin";
            admin.avatarColor = "#06b6d4";
            admin.createdAt = DateTime.UtcNow.ToString("o");
            admin.lastLoginAt = "";
            admin.highScore = 0;
            admin.gamesPlayed = 0;
            db.users.Add(admin);

            db.news.AddRange(CreateFallbackNews());
            db.knowledge.AddRange(CreateSeedKnowledge());
            return db;
        }

        private List<NewsItem> CreateFallbackNews()
        {
            string now = DateTime.UtcNow.ToString("o");
            List<NewsItem> items = new List<NewsItem>();

            items.Add(new NewsItem
            {
                id = "seed_lk_1",
                title = "Sri Lanka's Digital Public Infrastructure & AI Readiness Expands Across Colombo Tech Hubs",
                summary = "Local engineering teams, fintech startups, and university research labs across Colombo and Kandy are accelerating cloud-native and AI product launches.",
                url = "https://news.google.com/search?q=Sri+Lanka+technology",
                source = "TechPulse LK Desk",
                region = "LK",
                category = "Sri Lanka Tech",
                publishedAt = now,
                isPinned = false,
                isAutoFetched = false,
                createdAt = now
            });

            items.Add(new NewsItem
            {
                id = "seed_lk_2",
                title = "LankaPay & Local FinTech Ecosystem Roll Out Next-Gen Instant API Integrations",
                summary = "Sri Lankan payment infrastructure continues modernizing developer APIs, QR interoperability, and real-time fraud monitoring for local merchants.",
                url = "https://news.google.com/search?q=Sri+Lanka+fintech+tech",
                source = "Lanka FinTech Watch",
                region = "LK",
                category = "Sri Lanka Tech",
                publishedAt = DateTime.UtcNow.AddHours(-3).ToString("o"),
                isPinned = false,
                isAutoFetched = false,
                createdAt = now
            });

            items.Add(new NewsItem
            {
                id = "seed_gl_1",
                title = "Next-Generation Multimodal AI Models Bring Real-Time Reasoning to Edge Devices",
                summary = "New lightweight quantized neural architectures allow developers to run multimodal reasoning directly on laptops and mobile silicon with minimal latency.",
                url = "https://news.google.com/topics/CAAqJggKIiBDQkFTRWdvSUwyMHZNRGRqTVhZU0FtVnVHZ0pWVXlnQVAB",
                source = "Global Tech Wire",
                region = "GLOBAL",
                category = "AI & ML",
                publishedAt = DateTime.UtcNow.AddHours(-2).ToString("o"),
                isPinned = false,
                isAutoFetched = false,
                createdAt = now
            });

            items.Add(new NewsItem
            {
                id = "seed_gl_2",
                title = "Zero-Trust Cryptography & Post-Quantum TLS Adoption Accelerates Across Cloud Providers",
                summary = "Major cloud networks are enabling hybrid post-quantum key exchange by default to defend long-lived encrypted traffic against future decryption.",
                url = "https://news.google.com/topics/CAAqJggKIiBDQkFTRWdvSUwyMHZNRGRqTVhZU0FtVnVHZ0pWVXlnQVAB",
                source = "CyberSec Monitor",
                region = "GLOBAL",
                category = "Cybersecurity",
                publishedAt = DateTime.UtcNow.AddHours(-5).ToString("o"),
                isPinned = false,
                isAutoFetched = false,
                createdAt = now
            });

            return items;
        }

        private List<KnowledgeArticle> CreateSeedKnowledge()
        {
            string now = DateTime.UtcNow.ToString("o");
            List<KnowledgeArticle> list = new List<KnowledgeArticle>();

            list.Add(new KnowledgeArticle
            {
                id = "know_ai_llm",
                title = "How Modern AI & Large Language Models Actually Work",
                category = "AI & ML",
                difficulty = "Beginner",
                readTime = "6 min read",
                summary = "Understand tokens, embeddings, attention transformers, RAG pipelines, and why prompt context + tool-use powers modern AI agents.",
                content = "## From Text to Vectors\nEvery word or sub-word is split into **tokens** and mapped to high-dimensional vectors called **embeddings**.\n\n## The Transformer Attention Mechanism\nInstead of reading word-by-word like older RNNs, Transformers compute **Self-Attention** across every token in parallel, letting the model understand relationships across long codebases and documents.\n\n## Retrieval-Augmented Generation (RAG) & Agents\nTo keep answers grounded in live facts (like Sri Lankan news or your own codebase), systems combine vector search with tool calls so the model retrieves real data before responding.",
                tags = new List<string> { "Transformers", "RAG", "AI Agents" },
                author = "TechPulse Editorial",
                createdAt = now,
                updatedAt = now
            });

            list.Add(new KnowledgeArticle
            {
                id = "know_zero_trust",
                title = "Zero-Trust Web Security: Hashing, HMAC Tokens & Bot Defense",
                category = "Cybersecurity",
                difficulty = "Intermediate",
                readTime = "7 min read",
                summary = "Learn how production apps protect user databases using salted PBKDF2 hashing, signed session tokens, RBAC, and anti-bot verification.",
                content = "## Never Store Plain Passwords\nAlways hash passwords with a unique per-user cryptographic **salt** and a slow key-derivation function like **PBKDF2**, **Argon2**, or **bcrypt**.\n\n## Role-Based Access Control (RBAC)\nNever rely on hiding UI buttons alone! Every sensitive API route (like `/api/admin/users`) must verify the session token server-side and check `role == \"admin\"` before returning data.\n\n## Layered Bot Verification\nCombine cryptographic challenge tokens, honeypot traps, timing checks, and rate limiting to block automated credential stuffing.",
                tags = new List<string> { "PBKDF2", "RBAC", "Anti-Bot" },
                author = "SecOps Lab LK",
                createdAt = now,
                updatedAt = now
            });

            list.Add(new KnowledgeArticle
            {
                id = "know_lk_ecosystem",
                title = "Inside Sri Lanka's Tech Ecosystem: Careers, SaaS & Open Source",
                category = "Sri Lanka Tech",
                difficulty = "Beginner",
                readTime = "5 min read",
                summary = "A practical guide to Sri Lanka's software engineering hubs, global remote opportunities, fintech platforms, and open-source communities.",
                content = "## Building for the World from Sri Lanka\nSri Lankan engineers power global enterprise software, fintech infrastructure, telco APIs, and AI startups across Colombo, Kandy, and Galle.\n\n## Key Skills in High Demand\n- **Full-Stack TypeScript / Cloud Native** (Docker, Kubernetes, Serverless)\n- **AI Engineering & Data Pipelines** (Python, Vector DBs, Evaluation)\n- **Cybersecurity & FinTech Compliance** (OAuth 2.0, PCI-DSS, API Security)\n\n## Growing Through Community\nJoin local tech meetups, hackathons, and contribute to open-source repositories to accelerate real-world experience.",
                tags = new List<string> { "Sri Lanka", "Careers", "Startups" },
                author = "Colombo Dev Guild",
                createdAt = now,
                updatedAt = now
            });

            list.Add(new KnowledgeArticle
            {
                id = "know_cloud_arch",
                title = "Designing High-Availability Cloud APIs & Caching Layers",
                category = "Cloud & Dev",
                difficulty = "Advanced",
                readTime = "8 min read",
                summary = "Master load balancing, atomic database writes, CDN edge caching, and background schedulers for resilient web platforms.",
                content = "## Atomic Persistence & Concurrency\nWhen multiple users update state concurrently, protect shared storage with read-write locks and atomic temp-file swaps so crashes never corrupt your database.\n\n## Background Workers & Auto-Sync\nDecouple heavy tasks (like fetching external RSS feeds or sending notifications) into scheduled background workers so user requests stay sub-20ms.\n\n## Observability\nAlways track latency, error rates, and sync timestamps so administrators can spot issues immediately.",
                tags = new List<string> { "Architecture", "Caching", "APIs" },
                author = "Cloud Guild",
                createdAt = now,
                updatedAt = now
            });

            return list;
        }

        private void SaveInternal()
        {
            string json = _json.Serialize(_data);
            string tmp = _dbPath + ".tmp";
            File.WriteAllText(tmp, json, Encoding.UTF8);
            if (File.Exists(_dbPath))
            {
                File.Copy(tmp, _dbPath, true);
                File.Delete(tmp);
            }
            else
            {
                File.Move(tmp, _dbPath);
            }
        }

        public T Read<T>(Func<DbData, T> fn)
        {
            _rwLock.EnterReadLock();
            try
            {
                return fn(_data);
            }
            finally
            {
                _rwLock.ExitReadLock();
            }
        }

        public T Write<T>(Func<DbData, T> fn)
        {
            _rwLock.EnterWriteLock();
            try
            {
                T res = fn(_data);
                SaveInternal();
                return res;
            }
            finally
            {
                _rwLock.ExitWriteLock();
            }
        }
    }

    public class NewsSyncService
    {
        private readonly DatabaseStore _db;
        private readonly object _syncLock = new object();
        private bool _isSyncing = false;

        public NewsSyncService(DatabaseStore db)
        {
            _db = db;
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
        }

        public Dictionary<string, object> SyncNow(bool force)
        {
            lock (_syncLock)
            {
                if (_isSyncing)
                {
                    Dictionary<string, object> busy = new Dictionary<string, object>();
                    busy["ok"] = false;
                    busy["message"] = "Sync already in progress.";
                    return busy;
                }
                _isSyncing = true;
            }

            try
            {
                bool shouldRun = force;
                int intervalHours = 24;
                _db.Read(delegate(DbData db)
                {
                    intervalHours = db.siteConfig.autoUpdateHours > 0 ? db.siteConfig.autoUpdateHours : 24;
                    if (string.IsNullOrEmpty(db.siteConfig.lastNewsSyncAt))
                    {
                        shouldRun = true;
                    }
                    else
                    {
                        DateTime last;
                        if (DateTime.TryParse(db.siteConfig.lastNewsSyncAt, out last))
                        {
                            if ((DateTime.UtcNow - last.ToUniversalTime()).TotalHours >= intervalHours)
                            {
                                shouldRun = true;
                            }
                        }
                        else
                        {
                            shouldRun = true;
                        }
                    }
                    return true;
                });

                if (!shouldRun)
                {
                    Dictionary<string, object> skipped = new Dictionary<string, object>();
                    skipped["ok"] = true;
                    skipped["skipped"] = true;
                    skipped["added"] = 0;
                    return skipped;
                }

                List<NewsItem> fetched = new List<NewsItem>();

                // Sri Lanka Tech Feeds
                fetched.AddRange(FetchRssFeed(
                    "https://news.google.com/rss/search?q=Sri+Lanka+technology+OR+startup+OR+software+OR+AI&hl=en-LK&gl=LK&ceid=LK:en",
                    "LK", "Google News LK", 15));

                // International Tech Feeds
                fetched.AddRange(FetchRssFeed(
                    "https://news.google.com/rss/headlines/section/topic/TECHNOLOGY?hl=en-US&gl=US&ceid=US:en",
                    "GLOBAL", "Google News Tech", 15));
                fetched.AddRange(FetchRssFeed(
                    "https://www.theverge.com/rss/index.xml",
                    "GLOBAL", "The Verge", 10));
                fetched.AddRange(FetchRssFeed(
                    "https://feeds.arstechnica.com/arstechnica/technology-lab",
                    "GLOBAL", "Ars Technica", 10));

                int addedCount = _db.Write(delegate(DbData db)
                {
                    HashSet<string> existingTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    HashSet<string> existingUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (NewsItem item in db.news)
                    {
                        if (!string.IsNullOrEmpty(item.title)) existingTitles.Add(item.title.Trim());
                        if (!string.IsNullOrEmpty(item.url)) existingUrls.Add(item.url.Trim());
                    }

                    int added = 0;
                    foreach (NewsItem item in fetched)
                    {
                        if (string.IsNullOrWhiteSpace(item.title)) continue;
                        if (existingTitles.Contains(item.title.Trim())) continue;
                        if (!string.IsNullOrEmpty(item.url) && existingUrls.Contains(item.url.Trim())) continue;

                        existingTitles.Add(item.title.Trim());
                        if (!string.IsNullOrEmpty(item.url)) existingUrls.Add(item.url.Trim());
                        db.news.Add(item);
                        added++;
                    }

                    // Sort newest first, pinned first
                    db.news = db.news
                        .OrderByDescending(delegate(NewsItem n) { return n.isPinned ? 1 : 0; })
                        .ThenByDescending(delegate(NewsItem n) { return ParseDateSafe(n.publishedAt); })
                        .ToList();

                    // Cap auto-fetched items to keep DB fast while preserving all pinned/manual items
                    List<NewsItem> kept = new List<NewsItem>();
                    int autoCount = 0;
                    foreach (NewsItem n in db.news)
                    {
                        if (n.isPinned || !n.isAutoFetched)
                        {
                            kept.Add(n);
                        }
                        else if (autoCount < 70)
                        {
                            kept.Add(n);
                            autoCount++;
                        }
                    }
                    db.news = kept;

                    DateTime nowUtc = DateTime.UtcNow;
                    int hrs = db.siteConfig.autoUpdateHours > 0 ? db.siteConfig.autoUpdateHours : 24;
                    db.siteConfig.lastNewsSyncAt = nowUtc.ToString("o");
                    db.siteConfig.nextNewsSyncAt = nowUtc.AddHours(hrs).ToString("o");
                    return added;
                });

                Dictionary<string, object> res = new Dictionary<string, object>();
                res["ok"] = true;
                res["added"] = addedCount;
                res["fetched"] = fetched.Count;
                return res;
            }
            finally
            {
                lock (_syncLock)
                {
                    _isSyncing = false;
                }
            }
        }

        private DateTime ParseDateSafe(string iso)
        {
            DateTime dt;
            if (DateTime.TryParse(iso, out dt)) return dt.ToUniversalTime();
            return DateTime.MinValue;
        }

        private List<NewsItem> FetchRssFeed(string url, string region, string defaultSource, int limit)
        {
            List<NewsItem> list = new List<NewsItem>();
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.UserAgent = "TechPulseLK/1.0 (+https://localhost)";
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                {
                    if (stream == null) return list;
                    XmlDocument doc = new XmlDocument();
                    doc.XmlResolver = null;
                    doc.Load(stream);

                    // RSS 2.0 <item>
                    XmlNodeList rssItems = doc.SelectNodes("//item");
                    if (rssItems != null && rssItems.Count > 0)
                    {
                        foreach (XmlNode node in rssItems)
                        {
                            if (list.Count >= limit) break;
                            string title = GetNodeText(node, "title");
                            string link = GetNodeText(node, "link");
                            string desc = CleanHtml(GetNodeText(node, "description"));
                            string pubDate = GetNodeText(node, "pubDate");
                            string source = GetNodeText(node, "source");
                            if (string.IsNullOrWhiteSpace(source)) source = defaultSource;

                            // Google News appends " - SourceName" to title
                            if (title.Contains(" - ") && source == defaultSource)
                            {
                                int idx = title.LastIndexOf(" - ");
                                if (idx > 10)
                                {
                                    source = title.Substring(idx + 3).Trim();
                                    title = title.Substring(0, idx).Trim();
                                }
                            }

                            if (string.IsNullOrWhiteSpace(desc) || desc.Length < 20)
                            {
                                desc = string.Format("Latest {0} technology coverage reported by {1}. Click through to read the full technical breakdown.",
                                    region == "LK" ? "Sri Lankan" : "global", source);
                            }

                            list.Add(BuildNewsItem(title, desc, link, source, region, pubDate));
                        }
                    }
                    else
                    {
                        // Atom <entry> (e.g., The Verge)
                        XmlNamespaceManager nsmgr = new XmlNamespaceManager(doc.NameTable);
                        nsmgr.AddNamespace("atom", "http://www.w3.org/2005/Atom");
                        XmlNodeList entries = doc.SelectNodes("//atom:entry", nsmgr);
                        if (entries == null || entries.Count == 0) entries = doc.SelectNodes("//*[local-name()='entry']");
                        if (entries != null)
                        {
                            foreach (XmlNode entry in entries)
                            {
                                if (list.Count >= limit) break;
                                string title = GetLocalNodeText(entry, "title");
                                string summary = CleanHtml(GetLocalNodeText(entry, "summary"));
                                if (string.IsNullOrWhiteSpace(summary)) summary = CleanHtml(GetLocalNodeText(entry, "content"));
                                string updated = GetLocalNodeText(entry, "published");
                                if (string.IsNullOrWhiteSpace(updated)) updated = GetLocalNodeText(entry, "updated");

                                string link = "";
                                XmlNode linkNode = entry.SelectSingleNode("*[local-name()='link']");
                                if (linkNode != null && linkNode.Attributes != null && linkNode.Attributes["href"] != null)
                                {
                                    link = linkNode.Attributes["href"].Value;
                                }

                                if (string.IsNullOrWhiteSpace(summary) || summary.Length < 20)
                                {
                                    summary = string.Format("Breaking technology release covered by {0}.", defaultSource);
                                }

                                list.Add(BuildNewsItem(title, summary, link, defaultSource, region, updated));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[NewsSync] Feed skip (" + url + "): " + ex.Message);
            }
            return list;
        }

        private NewsItem BuildNewsItem(string title, string summary, string link, string source, string region, string dateRaw)
        {
            DateTime dt;
            if (!DateTime.TryParse(dateRaw, out dt)) dt = DateTime.UtcNow;
            if (summary.Length > 240) summary = summary.Substring(0, 237) + "...";

            NewsItem item = new NewsItem();
            item.id = "news_" + CryptoHelper.Sha256Hex((title ?? "") + "|" + (link ?? "")).Substring(0, 14);
            item.title = WebUtility.HtmlDecode((title ?? "").Trim());
            item.summary = WebUtility.HtmlDecode((summary ?? "").Trim());
            item.url = (link ?? "").Trim();
            item.source = WebUtility.HtmlDecode((source ?? "").Trim());
            item.region = region;
            item.category = InferCategory(item.title + " " + item.summary, region);
            item.publishedAt = dt.ToUniversalTime().ToString("o");
            item.isPinned = false;
            item.isAutoFetched = true;
            item.createdAt = DateTime.UtcNow.ToString("o");
            return item;
        }

        private string InferCategory(string text, string region)
        {
            string lower = (text ?? "").ToLowerInvariant();
            if (lower.Contains("ai") || lower.Contains("llm") || lower.Contains("gemini") || lower.Contains("openai") || lower.Contains("gpt") || lower.Contains("claude") || lower.Contains("neural"))
                return "AI & ML";
            if (lower.Contains("cyber") || lower.Contains("hack") || lower.Contains("breach") || lower.Contains("security") || lower.Contains("malware") || lower.Contains("ransom"))
                return "Cybersecurity";
            if (lower.Contains("apple") || lower.Contains("iphone") || lower.Contains("android") || lower.Contains("samsung") || lower.Contains("nvidia") || lower.Contains("chip") || lower.Contains("gpu") || lower.Contains("laptop"))
                return "Hardware & Devices";
            if (lower.Contains("cloud") || lower.Contains("linux") || lower.Contains("docker") || lower.Contains("developer") || lower.Contains("software") || lower.Contains("code"))
                return "Cloud & Dev";
            if (region == "LK")
                return "Sri Lanka Tech";
            return "Tech & Innovation";
        }

        private string GetNodeText(XmlNode parent, string childName)
        {
            XmlNode n = parent.SelectSingleNode(childName);
            return n != null ? n.InnerText : "";
        }

        private string GetLocalNodeText(XmlNode parent, string localName)
        {
            XmlNode n = parent.SelectSingleNode("*[local-name()='" + localName + "']");
            return n != null ? n.InnerText : "";
        }

        private string CleanHtml(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";
            string decoded = WebUtility.HtmlDecode(html);
            string stripped = Regex.Replace(decoded, "<[^>]+>", " ");
            stripped = Regex.Replace(stripped, "\\s+", " ").Trim();
            return stripped;
        }
    }

    public class HttpServerApp
    {
        private readonly string _rootDir;
        private readonly string _publicDir;
        private readonly DatabaseStore _db;
        private readonly BotGuard _botGuard;
        private readonly NewsSyncService _newsSync;
        private readonly JavaScriptSerializer _json;
        private HttpListener _listener;
        private Timer _autoSyncTimer;

        private static readonly string[] AvatarPalette = new string[]
        {
            "#06b6d4", "#8b5cf6", "#10b981", "#f59e0b", "#ec4899", "#3b82f6"
        };

        public HttpServerApp(string rootDir)
        {
            _rootDir = rootDir;
            _publicDir = Path.Combine(rootDir, "public");
            _db = new DatabaseStore(Path.Combine(rootDir, "data", "db.json"));
            _botGuard = new BotGuard();
            _newsSync = new NewsSyncService(_db);
            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = 32 * 1024 * 1024;
        }

        public void Start(int port)
        {
            _listener = new HttpListener();
            _listener.Prefixes.Add(string.Format("http://localhost:{0}/", port));
            _listener.Prefixes.Add(string.Format("http://127.0.0.1:{0}/", port));
            _listener.Start();

            // Trigger startup daily auto-update check in background
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { _newsSync.SyncNow(false); }
                catch (Exception ex) { Console.WriteLine("[StartupSync] " + ex.Message); }
            });

            // Check every 30 minutes for daily auto-update
            _autoSyncTimer = new Timer(delegate
            {
                try { _newsSync.SyncNow(false); }
                catch (Exception ex) { Console.WriteLine("[TimerSync] " + ex.Message); }
            }, null, TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(30));

            Console.WriteLine(string.Format("TechPulse LK Server running on http://localhost:{0}/", port));

            while (_listener.IsListening)
            {
                try
                {
                    HttpListenerContext ctx = _listener.GetContext();
                    ThreadPool.QueueUserWorkItem(delegate { HandleContext(ctx); });
                }
                catch (HttpListenerException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[Listener] " + ex.Message);
                }
            }
        }

        public void Stop()
        {
            if (_autoSyncTimer != null) _autoSyncTimer.Dispose();
            if (_listener != null && _listener.IsListening) _listener.Stop();
        }

        private void HandleContext(HttpListenerContext ctx)
        {
            try
            {
                string path = ctx.Request.Url.AbsolutePath;
                string method = ctx.Request.HttpMethod.ToUpperInvariant();

                ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
                ctx.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
                ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

                if (path.StartsWith("/api/"))
                {
                    HandleApi(ctx, path, method);
                }
                else
                {
                    ServeStatic(ctx, path);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[RequestErr] " + ex.Message);
                try { SendJson(ctx, 500, new { ok = false, error = "Internal server error." }); } catch { }
            }
        }

        private void HandleApi(HttpListenerContext ctx, string path, string method)
        {
            string clientIp = ctx.Request.RemoteEndPoint != null ? ctx.Request.RemoteEndPoint.Address.ToString() : "unknown";
            UserRecord currentUser = AuthenticateRequest(ctx);

            if (path == "/api/health" && method == "GET")
            {
                SendJson(ctx, 200, new { ok = true, time = DateTime.UtcNow.ToString("o") });
                return;
            }

            if (path == "/api/bootstrap" && method == "GET")
            {
                var payload = _db.Read(delegate(DbData db)
                {
                    Dictionary<string, object> cfg = new Dictionary<string, object>();
                    cfg["siteName"] = db.siteConfig.siteName;
                    cfg["tagline"] = db.siteConfig.tagline;
                    cfg["announcement"] = db.siteConfig.announcement;
                    cfg["heroBadge"] = db.siteConfig.heroBadge;
                    cfg["heroTitle"] = db.siteConfig.heroTitle;
                    cfg["heroSubtitle"] = db.siteConfig.heroSubtitle;
                    cfg["googleClientId"] = db.siteConfig.googleClientId ?? "";
                    cfg["autoUpdateHours"] = db.siteConfig.autoUpdateHours;
                    cfg["lastNewsSyncAt"] = db.siteConfig.lastNewsSyncAt;
                    cfg["nextNewsSyncAt"] = db.siteConfig.nextNewsSyncAt;

                    Dictionary<string, object> res = new Dictionary<string, object>();
                    res["ok"] = true;
                    res["siteConfig"] = cfg;
                    res["news"] = db.news;
                    res["knowledge"] = db.knowledge;
                    res["currentUser"] = currentUser != null ? SafeUserDto(currentUser) : null;
                    return res;
                });
                SendJson(ctx, 200, payload);
                return;
            }

            if (path == "/api/news" && method == "GET")
            {
                string region = (ctx.Request.QueryString["region"] ?? "ALL").ToUpperInvariant();
                string category = ctx.Request.QueryString["category"] ?? "ALL";
                string q = (ctx.Request.QueryString["q"] ?? "").Trim().ToLowerInvariant();

                List<NewsItem> items = _db.Read(delegate(DbData db)
                {
                    return db.news.Where(delegate(NewsItem n)
                    {
                        if (region != "ALL" && !string.Equals(n.region, region, StringComparison.OrdinalIgnoreCase)) return false;
                        if (category != "ALL" && !string.Equals(n.category, category, StringComparison.OrdinalIgnoreCase)) return false;
                        if (!string.IsNullOrEmpty(q))
                        {
                            string hay = ((n.title ?? "") + " " + (n.summary ?? "") + " " + (n.source ?? "")).ToLowerInvariant();
                            if (!hay.Contains(q)) return false;
                        }
                        return true;
                    }).ToList();
                });
                SendJson(ctx, 200, new { ok = true, news = items });
                return;
            }

            if (path == "/api/knowledge" && method == "GET")
            {
                var articles = _db.Read(delegate(DbData db) { return db.knowledge; });
                SendJson(ctx, 200, new { ok = true, knowledge = articles });
                return;
            }

            if (path == "/api/auth/challenge" && method == "GET")
            {
                if (!_botGuard.CheckRateLimit(clientIp + ":challenge", 40, 60))
                {
                    SendJson(ctx, 429, new { ok = false, error = "Too many challenge requests. Wait a moment." });
                    return;
                }
                string secret = _db.Read(delegate(DbData db) { return db.siteConfig.hmacSecret; });
                SendJson(ctx, 200, new { ok = true, challenge = _botGuard.CreateChallenge(secret) });
                return;
            }

            if (path == "/api/auth/check-username" && method == "GET")
            {
                string raw = (ctx.Request.QueryString["username"] ?? "").Trim();
                string validationErr;
                if (!ValidateUsername(raw, out validationErr))
                {
                    SendJson(ctx, 200, new { ok = true, valid = false, available = false, reason = validationErr });
                    return;
                }
                string lower = raw.ToLowerInvariant();
                bool exists = _db.Read(delegate(DbData db)
                {
                    return db.users.Any(delegate(UserRecord u) { return u.usernameLower == lower; });
                });
                SendJson(ctx, 200, new
                {
                    ok = true,
                    valid = true,
                    available = !exists,
                    reason = exists ? "Username is already taken. Choose another unique username." : "Username is available!"
                });
                return;
            }

            if (path == "/api/auth/me" && method == "GET")
            {
                SendJson(ctx, 200, new { ok = true, user = currentUser != null ? SafeUserDto(currentUser) : null });
                return;
            }

            if (path == "/api/auth/register" && method == "POST")
            {
                if (!_botGuard.CheckRateLimit(clientIp + ":auth", 15, 60))
                {
                    SendJson(ctx, 429, new { ok = false, error = "Rate limit reached. Please wait 60 seconds." });
                    return;
                }

                Dictionary<string, object> body = ReadJsonBody(ctx);
                if (body == null) { SendJson(ctx, 400, new { ok = false, error = "Invalid JSON payload." }); return; }

                string secret = _db.Read(delegate(DbData db) { return db.siteConfig.hmacSecret; });
                string botErr;
                if (!_botGuard.VerifyChallenge(
                    GetStr(body, "challengeToken"),
                    GetStr(body, "challengeAnswer"),
                    GetStr(body, "honeypot"),
                    GetBool(body, "sliderPassed"),
                    secret, out botErr))
                {
                    SendJson(ctx, 400, new { ok = false, error = botErr });
                    return;
                }

                string username = GetStr(body, "username").Trim();
                string email = GetStr(body, "email").Trim();
                string password = GetStr(body, "password");

                string userErr;
                if (!ValidateUsername(username, out userErr))
                {
                    SendJson(ctx, 400, new { ok = false, error = userErr });
                    return;
                }
                if (!IsValidEmail(email))
                {
                    SendJson(ctx, 400, new { ok = false, error = "Please enter a valid email address." });
                    return;
                }
                if (string.IsNullOrEmpty(password) || password.Length < 6)
                {
                    SendJson(ctx, 400, new { ok = false, error = "Password must be at least 6 characters long." });
                    return;
                }

                string usernameLower = username.ToLowerInvariant();
                string emailLower = email.ToLowerInvariant();

                string errMsg = null;
                UserRecord created = null;
                string rawToken = CryptoHelper.GenerateRandomHex(32);
                string tokenHash = CryptoHelper.Sha256Hex(rawToken);

                _db.Write(delegate(DbData db)
                {
                    if (db.users.Any(delegate(UserRecord u) { return u.usernameLower == usernameLower; }))
                    {
                        errMsg = "That username is already taken. Usernames cannot repeat.";
                        return false;
                    }
                    if (db.users.Any(delegate(UserRecord u) { return u.emailLower == emailLower; }))
                    {
                        errMsg = "An account with this email already exists. Please Sign In instead.";
                        return false;
                    }

                    string salt = CryptoHelper.GenerateRandomHex(16);
                    UserRecord rec = new UserRecord();
                    rec.id = "usr_" + CryptoHelper.GenerateRandomHex(8);
                    rec.username = username;
                    rec.usernameLower = usernameLower;
                    rec.email = email;
                    rec.emailLower = emailLower;
                    rec.salt = salt;
                    rec.passwordHash = CryptoHelper.HashPassword(password, salt);
                    rec.provider = "email";
                    rec.googleSub = "";
                    rec.role = "user";
                    rec.avatarColor = AvatarPalette[Math.Abs(usernameLower.GetHashCode()) % AvatarPalette.Length];
                    rec.createdAt = DateTime.UtcNow.ToString("o");
                    rec.lastLoginAt = DateTime.UtcNow.ToString("o");
                    rec.highScore = 0;
                    rec.gamesPlayed = 0;

                    db.users.Add(rec);
                    db.sessions.Add(new SessionRecord
                    {
                        tokenHash = tokenHash,
                        userId = rec.id,
                        createdAt = DateTime.UtcNow.ToString("o"),
                        expiresAt = DateTime.UtcNow.AddDays(7).ToString("o"),
                        lastSeenAt = DateTime.UtcNow.ToString("o")
                    });
                    created = rec;
                    return true;
                });

                if (errMsg != null)
                {
                    SendJson(ctx, 409, new { ok = false, error = errMsg });
                    return;
                }

                SetSessionCookie(ctx, rawToken);
                SendJson(ctx, 201, new { ok = true, user = SafeUserDto(created), token = rawToken });
                return;
            }

            if (path == "/api/auth/login" && method == "POST")
            {
                if (!_botGuard.CheckRateLimit(clientIp + ":auth", 15, 60))
                {
                    SendJson(ctx, 429, new { ok = false, error = "Too many login attempts. Wait 60 seconds." });
                    return;
                }

                Dictionary<string, object> body = ReadJsonBody(ctx);
                if (body == null) { SendJson(ctx, 400, new { ok = false, error = "Invalid JSON payload." }); return; }

                string secret = _db.Read(delegate(DbData db) { return db.siteConfig.hmacSecret; });
                string botErr;
                if (!_botGuard.VerifyChallenge(
                    GetStr(body, "challengeToken"),
                    GetStr(body, "challengeAnswer"),
                    GetStr(body, "honeypot"),
                    GetBool(body, "sliderPassed"),
                    secret, out botErr))
                {
                    SendJson(ctx, 400, new { ok = false, error = botErr });
                    return;
                }

                string identifier = GetStr(body, "identifier").Trim();
                if (string.IsNullOrEmpty(identifier)) identifier = GetStr(body, "email").Trim();
                string password = GetStr(body, "password");

                if (string.IsNullOrEmpty(identifier) || string.IsNullOrEmpty(password))
                {
                    SendJson(ctx, 400, new { ok = false, error = "Email/Username and password are required." });
                    return;
                }

                string idLower = identifier.ToLowerInvariant();
                string rawToken = CryptoHelper.GenerateRandomHex(32);
                string tokenHash = CryptoHelper.Sha256Hex(rawToken);
                string loginErr = null;
                UserRecord matched = null;

                _db.Write(delegate(DbData db)
                {
                    UserRecord u = db.users.FirstOrDefault(delegate(UserRecord x)
                    {
                        return x.emailLower == idLower || x.usernameLower == idLower;
                    });

                    if (u == null)
                    {
                        loginErr = "No account found with that email or username.";
                        return false;
                    }
                    if (u.provider == "google" && string.IsNullOrEmpty(u.passwordHash))
                    {
                        loginErr = "This account uses Google Sign-In. Please click 'Continue with Google'.";
                        return false;
                    }

                    string computed = CryptoHelper.HashPassword(password, u.salt ?? "");
                    if (!CryptoHelper.FixedTimeEquals(computed, u.passwordHash ?? ""))
                    {
                        loginErr = "Incorrect password. Please check your credentials.";
                        return false;
                    }

                    u.lastLoginAt = DateTime.UtcNow.ToString("o");
                    PruneExpiredSessions(db);
                    db.sessions.Add(new SessionRecord
                    {
                        tokenHash = tokenHash,
                        userId = u.id,
                        createdAt = DateTime.UtcNow.ToString("o"),
                        expiresAt = DateTime.UtcNow.AddDays(7).ToString("o"),
                        lastSeenAt = DateTime.UtcNow.ToString("o")
                    });
                    matched = u;
                    return true;
                });

                if (loginErr != null)
                {
                    SendJson(ctx, 401, new { ok = false, error = loginErr });
                    return;
                }

                SetSessionCookie(ctx, rawToken);
                SendJson(ctx, 200, new { ok = true, user = SafeUserDto(matched), token = rawToken });
                return;
            }

            if (path == "/api/auth/google" && method == "POST")
            {
                if (!_botGuard.CheckRateLimit(clientIp + ":auth", 15, 60))
                {
                    SendJson(ctx, 429, new { ok = false, error = "Too many attempts. Wait 60 seconds." });
                    return;
                }

                Dictionary<string, object> body = ReadJsonBody(ctx);
                if (body == null) { SendJson(ctx, 400, new { ok = false, error = "Invalid JSON payload." }); return; }

                string secret = _db.Read(delegate(DbData db) { return db.siteConfig.hmacSecret; });
                string configuredClientId = _db.Read(delegate(DbData db) { return db.siteConfig.googleClientId ?? ""; });

                string botErr;
                if (!_botGuard.VerifyChallenge(
                    GetStr(body, "challengeToken"),
                    GetStr(body, "challengeAnswer"),
                    GetStr(body, "honeypot"),
                    GetBool(body, "sliderPassed"),
                    secret, out botErr))
                {
                    SendJson(ctx, 400, new { ok = false, error = botErr });
                    return;
                }

                string credential = GetStr(body, "credential");
                string googleEmail = "";
                string googleSub = "";

                if (!string.IsNullOrWhiteSpace(configuredClientId) && !string.IsNullOrWhiteSpace(credential))
                {
                    string verifyErr;
                    if (!VerifyRealGoogleIdToken(credential, configuredClientId, out googleEmail, out googleSub, out verifyErr))
                    {
                        SendJson(ctx, 401, new { ok = false, error = verifyErr });
                        return;
                    }
                }
                else
                {
                    // Local Google OAuth mode when no Google Cloud Client ID is set yet
                    googleEmail = GetStr(body, "demoEmail").Trim();
                    if (!IsValidEmail(googleEmail))
                    {
                        SendJson(ctx, 400, new { ok = false, error = "Please enter a valid Google email address." });
                        return;
                    }
                    googleSub = "local_google_" + CryptoHelper.Sha256Hex(googleEmail.ToLowerInvariant()).Substring(0, 16);
                }

                string emailLower = googleEmail.ToLowerInvariant();
                string requestedUsername = GetStr(body, "username").Trim();

                UserRecord existing = _db.Read(delegate(DbData db)
                {
                    return db.users.FirstOrDefault(delegate(UserRecord u)
                    {
                        return (!string.IsNullOrEmpty(u.googleSub) && u.googleSub == googleSub) || u.emailLower == emailLower;
                    });
                });

                if (existing == null && string.IsNullOrEmpty(requestedUsername))
                {
                    string baseName = Regex.Replace(emailLower.Split('@')[0], "[^a-z0-9_]", "_");
                    if (baseName.Length < 3) baseName = "tech_" + baseName;
                    if (baseName.Length > 16) baseName = baseName.Substring(0, 16);
                    string suggested = _db.Read(delegate(DbData db)
                    {
                        string cand = baseName;
                        int suffix = 1;
                        while (db.users.Any(delegate(UserRecord u) { return u.usernameLower == cand.ToLowerInvariant(); }))
                        {
                            cand = baseName + "_" + suffix.ToString();
                            suffix++;
                        }
                        return cand;
                    });

                    SendJson(ctx, 200, new
                    {
                        ok = true,
                        needsUsername = true,
                        email = googleEmail,
                        suggestedUsername = suggested
                    });
                    return;
                }

                if (existing == null)
                {
                    string uErr;
                    if (!ValidateUsername(requestedUsername, out uErr))
                    {
                        SendJson(ctx, 400, new { ok = false, error = uErr });
                        return;
                    }
                }

                string rawToken = CryptoHelper.GenerateRandomHex(32);
                string tokenHash = CryptoHelper.Sha256Hex(rawToken);
                string dbErr = null;
                UserRecord loggedUser = null;

                _db.Write(delegate(DbData db)
                {
                    UserRecord u = db.users.FirstOrDefault(delegate(UserRecord x)
                    {
                        return (!string.IsNullOrEmpty(x.googleSub) && x.googleSub == googleSub) || x.emailLower == emailLower;
                    });

                    if (u == null)
                    {
                        string uLower = requestedUsername.ToLowerInvariant();
                        if (db.users.Any(delegate(UserRecord x) { return x.usernameLower == uLower; }))
                        {
                            dbErr = "That username is already taken. Usernames cannot repeat.";
                            return false;
                        }

                        u = new UserRecord();
                        u.id = "usr_" + CryptoHelper.GenerateRandomHex(8);
                        u.username = requestedUsername;
                        u.usernameLower = uLower;
                        u.email = googleEmail;
                        u.emailLower = emailLower;
                        u.salt = "";
                        u.passwordHash = "";
                        u.provider = "google";
                        u.googleSub = googleSub;
                        u.role = "user";
                        u.avatarColor = AvatarPalette[Math.Abs(uLower.GetHashCode()) % AvatarPalette.Length];
                        u.createdAt = DateTime.UtcNow.ToString("o");
                        u.lastLoginAt = DateTime.UtcNow.ToString("o");
                        u.highScore = 0;
                        u.gamesPlayed = 0;
                        db.users.Add(u);
                    }
                    else
                    {
                        if (string.IsNullOrEmpty(u.googleSub)) u.googleSub = googleSub;
                        u.lastLoginAt = DateTime.UtcNow.ToString("o");
                    }

                    PruneExpiredSessions(db);
                    db.sessions.Add(new SessionRecord
                    {
                        tokenHash = tokenHash,
                        userId = u.id,
                        createdAt = DateTime.UtcNow.ToString("o"),
                        expiresAt = DateTime.UtcNow.AddDays(7).ToString("o"),
                        lastSeenAt = DateTime.UtcNow.ToString("o")
                    });
                    loggedUser = u;
                    return true;
                });

                if (dbErr != null)
                {
                    SendJson(ctx, 409, new { ok = false, error = dbErr });
                    return;
                }

                SetSessionCookie(ctx, rawToken);
                SendJson(ctx, 200, new { ok = true, user = SafeUserDto(loggedUser), token = rawToken });
                return;
            }

            if (path == "/api/auth/logout" && method == "POST")
            {
                string rawToken = ExtractSessionToken(ctx);
                if (!string.IsNullOrEmpty(rawToken))
                {
                    string tokenHash = CryptoHelper.Sha256Hex(rawToken);
                    _db.Write(delegate(DbData db)
                    {
                        db.sessions.RemoveAll(delegate(SessionRecord s) { return s.tokenHash == tokenHash; });
                        return true;
                    });
                }
                ClearSessionCookie(ctx);
                SendJson(ctx, 200, new { ok = true });
                return;
            }

            // MINI-GAME SCORE SUBMISSION (Login MANDATORY!)
            if (path == "/api/game/score" && method == "POST")
            {
                if (currentUser == null)
                {
                    SendJson(ctx, 401, new { ok = false, error = "Authentication required to play and save scores." });
                    return;
                }

                Dictionary<string, object> body = ReadJsonBody(ctx);
                int score = GetInt(body, "score", 0);
                if (score < 0 || score > 999999)
                {
                    SendJson(ctx, 400, new { ok = false, error = "Invalid score value." });
                    return;
                }

                UserRecord updated = _db.Write(delegate(DbData db)
                {
                    UserRecord u = db.users.FirstOrDefault(delegate(UserRecord x) { return x.id == currentUser.id; });
                    if (u == null) return null;
                    u.gamesPlayed += 1;
                    if (score > u.highScore) u.highScore = score;
                    return u;
                });

                SendJson(ctx, 200, new
                {
                    ok = true,
                    highScore = updated != null ? updated.highScore : score,
                    gamesPlayed = updated != null ? updated.gamesPlayed : 1
                });
                return;
            }

            // ================= ADMIN-ONLY ENDPOINTS =================
            if (path.StartsWith("/api/admin/"))
            {
                if (currentUser == null)
                {
                    SendJson(ctx, 401, new { ok = false, error = "Admin sign-in required." });
                    return;
                }
                if (!string.Equals(currentUser.role, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    SendJson(ctx, 403, new { ok = false, error = "Forbidden: Admin privileges required." });
                    return;
                }

                // Private users & online/active status — Admin ONLY!
                if (path == "/api/admin/users" && method == "GET")
                {
                    var usersList = _db.Read(delegate(DbData db)
                    {
                        DateTime now = DateTime.UtcNow;
                        HashSet<string> activeUserIds = new HashSet<string>();
                        foreach (SessionRecord s in db.sessions)
                        {
                            DateTime exp;
                            if (DateTime.TryParse(s.expiresAt, out exp) && exp.ToUniversalTime() > now)
                            {
                                activeUserIds.Add(s.userId);
                            }
                        }

                        return db.users.Select(delegate(UserRecord u)
                        {
                            Dictionary<string, object> dto = new Dictionary<string, object>();
                            dto["id"] = u.id;
                            dto["username"] = u.username;
                            dto["email"] = u.email;
                            dto["provider"] = u.provider;
                            dto["role"] = u.role;
                            dto["createdAt"] = u.createdAt;
                            dto["lastLoginAt"] = u.lastLoginAt;
                            dto["highScore"] = u.highScore;
                            dto["gamesPlayed"] = u.gamesPlayed;
                            dto["isLoggedIn"] = activeUserIds.Contains(u.id);
                            return dto;
                        }).ToList();
                    });
                    SendJson(ctx, 200, new { ok = true, users = usersList });
                    return;
                }

                if (path == "/api/admin/users/role" && method == "POST")
                {
                    Dictionary<string, object> body = ReadJsonBody(ctx);
                    string targetId = GetStr(body, "userId");
                    string newRole = GetStr(body, "role");
                    if (newRole != "admin" && newRole != "user")
                    {
                        SendJson(ctx, 400, new { ok = false, error = "Role must be 'admin' or 'user'." });
                        return;
                    }
                    string err = null;
                    _db.Write(delegate(DbData db)
                    {
                        UserRecord target = db.users.FirstOrDefault(delegate(UserRecord u) { return u.id == targetId; });
                        if (target == null) { err = "User not found."; return false; }
                        if (target.id == currentUser.id && newRole != "admin")
                        {
                            err = "You cannot demote yourself while logged in.";
                            return false;
                        }
                        target.role = newRole;
                        return true;
                    });
                    if (err != null) { SendJson(ctx, 400, new { ok = false, error = err }); return; }
                    SendJson(ctx, 200, new { ok = true });
                    return;
                }

                if (path == "/api/admin/config" && method == "POST")
                {
                    Dictionary<string, object> body = ReadJsonBody(ctx);
                    if (body == null) { SendJson(ctx, 400, new { ok = false, error = "Invalid JSON." }); return; }

                    SiteConfig updatedCfg = _db.Write(delegate(DbData db)
                    {
                        if (body.ContainsKey("siteName")) db.siteConfig.siteName = GetStr(body, "siteName").Trim();
                        if (body.ContainsKey("tagline")) db.siteConfig.tagline = GetStr(body, "tagline").Trim();
                        if (body.ContainsKey("announcement")) db.siteConfig.announcement = GetStr(body, "announcement").Trim();
                        if (body.ContainsKey("heroBadge")) db.siteConfig.heroBadge = GetStr(body, "heroBadge").Trim();
                        if (body.ContainsKey("heroTitle")) db.siteConfig.heroTitle = GetStr(body, "heroTitle").Trim();
                        if (body.ContainsKey("heroSubtitle")) db.siteConfig.heroSubtitle = GetStr(body, "heroSubtitle").Trim();
                        if (body.ContainsKey("googleClientId")) db.siteConfig.googleClientId = GetStr(body, "googleClientId").Trim();
                        if (body.ContainsKey("autoUpdateHours"))
                        {
                            int h = GetInt(body, "autoUpdateHours", 24);
                            if (h >= 1 && h <= 168) db.siteConfig.autoUpdateHours = h;
                        }
                        return db.siteConfig;
                    });

                    SendJson(ctx, 200, new
                    {
                        ok = true,
                        siteConfig = new
                        {
                            siteName = updatedCfg.siteName,
                            tagline = updatedCfg.tagline,
                            announcement = updatedCfg.announcement,
                            heroBadge = updatedCfg.heroBadge,
                            heroTitle = updatedCfg.heroTitle,
                            heroSubtitle = updatedCfg.heroSubtitle,
                            googleClientId = updatedCfg.googleClientId,
                            autoUpdateHours = updatedCfg.autoUpdateHours,
                            lastNewsSyncAt = updatedCfg.lastNewsSyncAt,
                            nextNewsSyncAt = updatedCfg.nextNewsSyncAt
                        }
                    });
                    return;
                }

                if (path == "/api/admin/news/sync" && method == "POST")
                {
                    Dictionary<string, object> syncRes = _newsSync.SyncNow(true);
                    var latest = _db.Read(delegate(DbData db)
                    {
                        return new
                        {
                            ok = true,
                            sync = syncRes,
                            news = db.news,
                            lastNewsSyncAt = db.siteConfig.lastNewsSyncAt,
                            nextNewsSyncAt = db.siteConfig.nextNewsSyncAt
                        };
                    });
                    SendJson(ctx, 200, latest);
                    return;
                }

                if (path == "/api/admin/news" && method == "POST")
                {
                    Dictionary<string, object> body = ReadJsonBody(ctx);
                    string id = GetStr(body, "id");
                    string title = GetStr(body, "title").Trim();
                    string summary = GetStr(body, "summary").Trim();
                    string url = GetStr(body, "url").Trim();
                    string source = GetStr(body, "source").Trim();
                    string region = GetStr(body, "region").Trim().ToUpperInvariant();
                    string category = GetStr(body, "category").Trim();
                    bool isPinned = GetBool(body, "isPinned");

                    if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(summary))
                    {
                        SendJson(ctx, 400, new { ok = false, error = "Title and summary are required." });
                        return;
                    }
                    if (region != "LK" && region != "GLOBAL") region = "LK";

                    NewsItem saved = _db.Write(delegate(DbData db)
                    {
                        NewsItem item = null;
                        if (!string.IsNullOrEmpty(id))
                        {
                            item = db.news.FirstOrDefault(delegate(NewsItem n) { return n.id == id; });
                        }
                        if (item == null)
                        {
                            item = new NewsItem();
                            item.id = "custom_" + CryptoHelper.GenerateRandomHex(6);
                            item.publishedAt = DateTime.UtcNow.ToString("o");
                            item.createdAt = DateTime.UtcNow.ToString("o");
                            item.isAutoFetched = false;
                            db.news.Insert(0, item);
                        }
                        item.title = title;
                        item.summary = summary;
                        item.url = string.IsNullOrEmpty(url) ? "#" : url;
                        item.source = string.IsNullOrEmpty(source) ? "TechPulse Admin" : source;
                        item.region = region;
                        item.category = string.IsNullOrEmpty(category) ? (region == "LK" ? "Sri Lanka Tech" : "Tech & Innovation") : category;
                        item.isPinned = isPinned;
                        return item;
                    });
                    SendJson(ctx, 200, new { ok = true, item = saved });
                    return;
                }

                if (path == "/api/admin/news" && method == "DELETE")
                {
                    string id = ctx.Request.QueryString["id"] ?? "";
                    _db.Write(delegate(DbData db)
                    {
                        db.news.RemoveAll(delegate(NewsItem n) { return n.id == id; });
                        return true;
                    });
                    SendJson(ctx, 200, new { ok = true });
                    return;
                }

                if (path == "/api/admin/knowledge" && method == "POST")
                {
                    Dictionary<string, object> body = ReadJsonBody(ctx);
                    string id = GetStr(body, "id");
                    string title = GetStr(body, "title").Trim();
                    string category = GetStr(body, "category").Trim();
                    string difficulty = GetStr(body, "difficulty").Trim();
                    string readTime = GetStr(body, "readTime").Trim();
                    string summary = GetStr(body, "summary").Trim();
                    string content = GetStr(body, "content").Trim();
                    string tagsRaw = GetStr(body, "tags");

                    if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(content))
                    {
                        SendJson(ctx, 400, new { ok = false, error = "Title and content are required." });
                        return;
                    }

                    List<string> tags = new List<string>();
                    foreach (string t in tagsRaw.Split(','))
                    {
                        string tr = t.Trim();
                        if (!string.IsNullOrEmpty(tr)) tags.Add(tr);
                    }

                    KnowledgeArticle saved = _db.Write(delegate(DbData db)
                    {
                        KnowledgeArticle art = null;
                        if (!string.IsNullOrEmpty(id))
                        {
                            art = db.knowledge.FirstOrDefault(delegate(KnowledgeArticle k) { return k.id == id; });
                        }
                        if (art == null)
                        {
                            art = new KnowledgeArticle();
                            art.id = "know_" + CryptoHelper.GenerateRandomHex(6);
                            art.createdAt = DateTime.UtcNow.ToString("o");
                            art.author = currentUser.username;
                            db.knowledge.Insert(0, art);
                        }
                        art.title = title;
                        art.category = string.IsNullOrEmpty(category) ? "Engineering" : category;
                        art.difficulty = string.IsNullOrEmpty(difficulty) ? "Intermediate" : difficulty;
                        art.readTime = string.IsNullOrEmpty(readTime) ? "5 min read" : readTime;
                        art.summary = string.IsNullOrEmpty(summary) ? content.Substring(0, Math.Min(140, content.Length)) : summary;
                        art.content = content;
                        art.tags = tags;
                        art.updatedAt = DateTime.UtcNow.ToString("o");
                        return art;
                    });
                    SendJson(ctx, 200, new { ok = true, article = saved });
                    return;
                }

                if (path == "/api/admin/knowledge" && method == "DELETE")
                {
                    string id = ctx.Request.QueryString["id"] ?? "";
                    _db.Write(delegate(DbData db)
                    {
                        db.knowledge.RemoveAll(delegate(KnowledgeArticle k) { return k.id == id; });
                        return true;
                    });
                    SendJson(ctx, 200, new { ok = true });
                    return;
                }
            }

            SendJson(ctx, 404, new { ok = false, error = "Endpoint not found." });
        }

        private bool VerifyRealGoogleIdToken(string idToken, string expectedClientId, out string email, out string sub, out string err)
        {
            email = "";
            sub = "";
            err = null;
            try
            {
                string url = "https://oauth2.googleapis.com/tokeninfo?id_token=" + Uri.EscapeDataString(idToken);
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = 8000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    Dictionary<string, object> data = _json.Deserialize<Dictionary<string, object>>(json);
                    string aud = data.ContainsKey("aud") ? Convert.ToString(data["aud"]) : "";
                    string verified = data.ContainsKey("email_verified") ? Convert.ToString(data["email_verified"]) : "";
                    email = data.ContainsKey("email") ? Convert.ToString(data["email"]) : "";
                    sub = data.ContainsKey("sub") ? Convert.ToString(data["sub"]) : "";

                    if (!string.Equals(aud, expectedClientId, StringComparison.Ordinal))
                    {
                        err = "Google token audience mismatch.";
                        return false;
                    }
                    if (!string.Equals(verified, "true", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(email))
                    {
                        err = "Google email is not verified.";
                        return false;
                    }
                    return true;
                }
            }
            catch
            {
                err = "Could not verify Google ID token.";
                return false;
            }
        }

        private UserRecord AuthenticateRequest(HttpListenerContext ctx)
        {
            string rawToken = ExtractSessionToken(ctx);
            if (string.IsNullOrEmpty(rawToken)) return null;
            string tokenHash = CryptoHelper.Sha256Hex(rawToken);
            DateTime now = DateTime.UtcNow;

            return _db.Read(delegate(DbData db)
            {
                SessionRecord sess = db.sessions.FirstOrDefault(delegate(SessionRecord s) { return s.tokenHash == tokenHash; });
                if (sess == null) return null;
                DateTime exp;
                if (!DateTime.TryParse(sess.expiresAt, out exp) || exp.ToUniversalTime() <= now) return null;
                return db.users.FirstOrDefault(delegate(UserRecord u) { return u.id == sess.userId; });
            });
        }

        private string ExtractSessionToken(HttpListenerContext ctx)
        {
            string auth = ctx.Request.Headers["Authorization"];
            if (!string.IsNullOrEmpty(auth) && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return auth.Substring(7).Trim();
            }
            Cookie c = ctx.Request.Cookies["tp_session"];
            return c != null ? c.Value : null;
        }

        private void SetSessionCookie(HttpListenerContext ctx, string rawToken)
        {
            ctx.Response.Headers.Add("Set-Cookie", string.Format("tp_session={0}; Path=/; HttpOnly; SameSite=Lax; Max-Age=604800", rawToken));
        }

        private void ClearSessionCookie(HttpListenerContext ctx)
        {
            ctx.Response.Headers.Add("Set-Cookie", "tp_session=; Path=/; HttpOnly; SameSite=Lax; Max-Age=0");
        }

        private void PruneExpiredSessions(DbData db)
        {
            DateTime now = DateTime.UtcNow;
            db.sessions.RemoveAll(delegate(SessionRecord s)
            {
                DateTime exp;
                return !DateTime.TryParse(s.expiresAt, out exp) || exp.ToUniversalTime() <= now;
            });
        }

        private Dictionary<string, object> SafeUserDto(UserRecord u)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["id"] = u.id;
            d["username"] = u.username;
            d["email"] = u.email;
            d["provider"] = u.provider;
            d["role"] = u.role;
            d["avatarColor"] = u.avatarColor;
            d["highScore"] = u.highScore;
            d["gamesPlayed"] = u.gamesPlayed;
            return d;
        }

        private bool ValidateUsername(string username, out string err)
        {
            err = null;
            if (string.IsNullOrWhiteSpace(username))
            {
                err = "Username is required.";
                return false;
            }
            if (username.Length < 3 || username.Length > 20)
            {
                err = "Username must be 3 to 20 characters.";
                return false;
            }
            if (!Regex.IsMatch(username, "^[a-zA-Z0-9_]+$"))
            {
                err = "Username can only contain letters, numbers, and underscores (_).";
                return false;
            }
            return true;
        }

        private bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            return Regex.IsMatch(email, "^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$");
        }

        private Dictionary<string, object> ReadJsonBody(HttpListenerContext ctx)
        {
            try
            {
                using (StreamReader sr = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding ?? Encoding.UTF8))
                {
                    string raw = sr.ReadToEnd();
                    if (string.IsNullOrWhiteSpace(raw)) return new Dictionary<string, object>();
                    return _json.Deserialize<Dictionary<string, object>>(raw);
                }
            }
            catch
            {
                return null;
            }
        }

        private string GetStr(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return "";
            return Convert.ToString(d[key]);
        }

        private bool GetBool(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return false;
            try { return Convert.ToBoolean(d[key]); } catch { return false; }
        }

        private int GetInt(Dictionary<string, object> d, string key, int fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            try { return Convert.ToInt32(d[key]); } catch { return fallback; }
        }

        private void SendJson(HttpListenerContext ctx, int statusCode, object obj)
        {
            string json = _json.Serialize(obj);
            byte[] buf = Encoding.UTF8.GetBytes(json);
            ctx.Response.StatusCode = statusCode;
            ctx.Response.ContentType = "application/json; charset=utf-8";
            ctx.Response.ContentLength64 = buf.Length;
            ctx.Response.OutputStream.Write(buf, 0, buf.Length);
            ctx.Response.OutputStream.Close();
        }

        private void ServeStatic(HttpListenerContext ctx, string urlPath)
        {
            if (urlPath == "/" || string.IsNullOrEmpty(urlPath)) urlPath = "/index.html";
            string rel = urlPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            string fullPath = Path.GetFullPath(Path.Combine(_publicDir, rel));

            // Prevent path traversal
            if (!fullPath.StartsWith(Path.GetFullPath(_publicDir), StringComparison.OrdinalIgnoreCase))
            {
                ctx.Response.StatusCode = 403;
                ctx.Response.Close();
                return;
            }

            if (!File.Exists(fullPath))
            {
                fullPath = Path.Combine(_publicDir, "index.html");
                if (!File.Exists(fullPath))
                {
                    ctx.Response.StatusCode = 404;
                    ctx.Response.Close();
                    return;
                }
            }

            byte[] bytes = File.ReadAllBytes(fullPath);
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = GetMimeType(Path.GetExtension(fullPath));
            ctx.Response.ContentLength64 = bytes.Length;
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
            ctx.Response.OutputStream.Close();
        }

        private string GetMimeType(string ext)
        {
            switch ((ext ?? "").ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".js": return "application/javascript; charset=utf-8";
                case ".json": return "application/json; charset=utf-8";
                case ".svg": return "image/svg+xml";
                case ".png": return "image/png";
                case ".ico": return "image/x-icon";
                default: return "application/octet-stream";
            }
        }
    }
}
