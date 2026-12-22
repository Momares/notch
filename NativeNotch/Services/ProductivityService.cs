using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace NativeNotch.Services
{
    public class HabitItem
    {
        public string Id = "";
        public string Title = "";
        public List<string> CompletedDates = new List<string>();

        public bool IsDoneOn(string dateKey)
        {
            return CompletedDates != null && CompletedDates.Contains(dateKey);
        }

        public void ToggleDate(string dateKey)
        {
            if (CompletedDates == null) CompletedDates = new List<string>();
            if (CompletedDates.Contains(dateKey))
                CompletedDates.Remove(dateKey);
            else
                CompletedDates.Add(dateKey);
        }

        public int GetStreak(DateTime today)
        {
            if (CompletedDates == null || CompletedDates.Count == 0) return 0;
            int streak = 0;
            DateTime cursor = today.Date;
            string todayKey = ProductivityService.DateKey(cursor);
            if (!CompletedDates.Contains(todayKey))
            {
                // Allow streak up to yesterday if today not yet checked
                cursor = cursor.AddDays(-1);
                if (!CompletedDates.Contains(ProductivityService.DateKey(cursor)))
                    return 0;
            }
            while (CompletedDates.Contains(ProductivityService.DateKey(cursor)))
            {
                streak++;
                cursor = cursor.AddDays(-1);
                if (streak > 3650) break;
            }
            return streak;
        }
    }

    public class TodoItem
    {
        public string Id = "";
        public string Title = "";
        public bool Done = false;
        public int TimeBoxMinutes = 0; // 0 = untimed, else 15/25/45/60...
        public string StartTime = "";  // e.g. "15:30" or ""
        public string CreatedDate = "";
    }

    public class ProductivityData
    {
        public List<HabitItem> Habits = new List<HabitItem>();
        public List<TodoItem> Todos = new List<TodoItem>();
    }

    public class ProductivityService
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4194304 };
        private readonly string _filePath;
        public ProductivityData Data { get; private set; }

        public ProductivityService()
        {
            _filePath = Path.Combine(AppSettings.GetAppDataDir(), "productivity.json");
            Data = Load();
        }

        public static string DateKey(DateTime dt)
        {
            return dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private ProductivityData Load()
        {
            return SafeStorage.ReadWithRecovery<ProductivityData>(
                _filePath,
                ParseJson,
                delegate { return new ProductivityData(); }
            );
        }

        private ProductivityData ParseJson(string raw)
        {
            ProductivityData result = new ProductivityData();
            Dictionary<string, object> root = Json.Deserialize<Dictionary<string, object>>(raw);
            if (root == null) throw new InvalidDataException("Empty productivity root JSON");

            if (root.ContainsKey("Habits"))
            {
                object[] arr = root["Habits"] as object[];
                System.Collections.ArrayList al = root["Habits"] as System.Collections.ArrayList;
                System.Collections.IEnumerable seq = (System.Collections.IEnumerable)arr ?? al;
                if (seq != null)
                {
                    foreach (object item in seq)
                    {
                        Dictionary<string, object> d = item as Dictionary<string, object>;
                        if (d == null) continue;
                        HabitItem h = new HabitItem();
                        h.Id = d.ContainsKey("Id") ? Convert.ToString(d["Id"]) : Guid.NewGuid().ToString("N");
                        h.Title = d.ContainsKey("Title") ? Convert.ToString(d["Title"]) : "";
                        if (d.ContainsKey("CompletedDates"))
                        {
                            System.Collections.IEnumerable dates = d["CompletedDates"] as System.Collections.IEnumerable;
                            if (dates != null)
                            {
                                foreach (object dt in dates)
                                {
                                    string s = Convert.ToString(dt);
                                    if (!string.IsNullOrEmpty(s)) h.CompletedDates.Add(s);
                                }
                            }
                        }
                        if (!string.IsNullOrEmpty(h.Title)) result.Habits.Add(h);
                    }
                }
            }

            if (root.ContainsKey("Todos"))
            {
                object[] arr = root["Todos"] as object[];
                System.Collections.ArrayList al = root["Todos"] as System.Collections.ArrayList;
                System.Collections.IEnumerable seq = (System.Collections.IEnumerable)arr ?? al;
                if (seq != null)
                {
                    foreach (object item in seq)
                    {
                        Dictionary<string, object> d = item as Dictionary<string, object>;
                        if (d == null) continue;
                        TodoItem t = new TodoItem();
                        t.Id = d.ContainsKey("Id") ? Convert.ToString(d["Id"]) : Guid.NewGuid().ToString("N");
                        t.Title = d.ContainsKey("Title") ? Convert.ToString(d["Title"]) : "";
                        t.Done = d.ContainsKey("Done") && Convert.ToBoolean(d["Done"]);
                        t.TimeBoxMinutes = d.ContainsKey("TimeBoxMinutes") ? Convert.ToInt32(d["TimeBoxMinutes"]) : 0;
                        t.StartTime = d.ContainsKey("StartTime") ? Convert.ToString(d["StartTime"]) : "";
                        t.CreatedDate = d.ContainsKey("CreatedDate") ? Convert.ToString(d["CreatedDate"]) : "";
                        if (!string.IsNullOrEmpty(t.Title)) result.Todos.Add(t);
                    }
                }
            }
            return result;
        }

        public void Save()
        {
            try
            {
                List<Dictionary<string, object>> habits = new List<Dictionary<string, object>>();
                for (int i = 0; i < Data.Habits.Count; i++)
                {
                    HabitItem h = Data.Habits[i];
                    habits.Add(new Dictionary<string, object> {
                        { "Id", h.Id },
                        { "Title", h.Title },
                        { "CompletedDates", h.CompletedDates }
                    });
                }

                List<Dictionary<string, object>> todos = new List<Dictionary<string, object>>();
                for (int i = 0; i < Data.Todos.Count; i++)
                {
                    TodoItem t = Data.Todos[i];
                    todos.Add(new Dictionary<string, object> {
                        { "Id", t.Id },
                        { "Title", t.Title },
                        { "Done", t.Done },
                        { "TimeBoxMinutes", t.TimeBoxMinutes },
                        { "StartTime", t.StartTime ?? "" },
                        { "CreatedDate", t.CreatedDate ?? "" }
                    });
                }

                Dictionary<string, object> payload = new Dictionary<string, object> {
                    { "Habits", habits },
                    { "Todos", todos }
                };
                SafeStorage.WriteAllTextAtomic(_filePath, Json.Serialize(payload));
            }
            catch (Exception ex)
            {
                AppLogger.Error("ProductivityService.Save", ex, 10);
            }
        }

        public HabitItem AddHabit(string title)
        {
            string clean = (title ?? "").Trim();
            if (clean.Length == 0) return null;
            HabitItem h = new HabitItem {
                Id = Guid.NewGuid().ToString("N"),
                Title = clean
            };
            Data.Habits.Add(h);
            Save();
            return h;
        }

        public void ToggleHabitToday(string id)
        {
            string today = DateKey(DateTime.Now);
            for (int i = 0; i < Data.Habits.Count; i++)
            {
                if (Data.Habits[i].Id == id)
                {
                    Data.Habits[i].ToggleDate(today);
                    Save();
                    return;
                }
            }
        }

        public void DeleteHabit(string id)
        {
            for (int i = 0; i < Data.Habits.Count; i++)
            {
                if (Data.Habits[i].Id == id)
                {
                    Data.Habits.RemoveAt(i);
                    Save();
                    return;
                }
            }
        }

        public TodoItem AddTodo(string title, int timeBoxMinutes, string startTime)
        {
            string clean = (title ?? "").Trim();
            if (clean.Length == 0) return null;
            TodoItem t = new TodoItem {
                Id = Guid.NewGuid().ToString("N"),
                Title = clean,
                Done = false,
                TimeBoxMinutes = timeBoxMinutes,
                StartTime = startTime ?? "",
                CreatedDate = DateKey(DateTime.Now)
            };
            Data.Todos.Insert(0, t);
            Save();
            return t;
        }

        public void ToggleTodo(string id)
        {
            for (int i = 0; i < Data.Todos.Count; i++)
            {
                if (Data.Todos[i].Id == id)
                {
                    Data.Todos[i].Done = !Data.Todos[i].Done;
                    Save();
                    return;
                }
            }
        }

        public void CycleTodoTimeBox(string id)
        {
            int[] presets = new int[] { 0, 15, 25, 45, 60 };
            for (int i = 0; i < Data.Todos.Count; i++)
            {
                if (Data.Todos[i].Id == id)
                {
                    int cur = Data.Todos[i].TimeBoxMinutes;
                    int next = presets[0];
                    for (int k = 0; k < presets.Length; k++)
                    {
                        if (presets[k] == cur)
                        {
                            next = presets[(k + 1) % presets.Length];
                            break;
                        }
                    }
                    Data.Todos[i].TimeBoxMinutes = next;
                    Save();
                    return;
                }
            }
        }

        public void DeleteTodo(string id)
        {
            for (int i = 0; i < Data.Todos.Count; i++)
            {
                if (Data.Todos[i].Id == id)
                {
                    Data.Todos.RemoveAt(i);
                    Save();
                    return;
                }
            }
        }

        public void ClearCompletedTodos()
        {
            bool changed = false;
            for (int i = Data.Todos.Count - 1; i >= 0; i--)
            {
                if (Data.Todos[i].Done)
                {
                    Data.Todos.RemoveAt(i);
                    changed = true;
                }
            }
            if (changed) Save();
        }
    }
}
