using System;
using System.Collections.Generic;
using System.Linq;

namespace OllamaJine
{
    /// <summary>
    /// Works out on which day the two of them did what. The game only keeps a list without any days. But every action takes a
    /// fixed number of thirds of a day, so the days follow from adding up.
    /// </summary>
    internal static class Diary
    {
        /// <summary>Messages of the events in which time passes without an action, and how many thirds of the day that takes.</summary>
        private static readonly Dictionary<string, int> LostTime = new Dictionary<string, int>
        {
            { "Event_Okiru_Afternoon001", 1 }, { "Event_Okiru_Night001", 2 }, // she gets up late
            { "Event_Sea_JINE003", 2 },                                       // a trip to the sea
            { "Event_Song_LINE007", 2 },                                      // a music video
            { "Event_Rentan_Comeback001", 3 }                                 // she needs a day off
        };

        /// <summary>Ame can't sleep, so there is one more action before the day is over.</summary>
        private const string Sleepless = "Event_Nerarenai_Night001";

        /// <param name="actions">All of them since the second day, oldest first.</param>
        /// <param name="length">How many thirds of a day an action takes.</param>
        /// <returns>The day of each action, or null if the sum doesn't lead to the present moment.</returns>
        public static List<int> Days(IEnumerable<string> actions, Func<string, int> length, List<ChatLine> chat, int today, int part)
        {
            var lost = new Dictionary<int, int>();
            var sleepless = new HashSet<int>();
            foreach (ChatLine line in chat.Where(any => !any.Typed))
            {
                string message = line.Source.Split(' ')[0];
                int time;
                if (LostTime.TryGetValue(message, out time)) lost[line.Day] = time;
                else if (message == Sleepless) sleepless.Add(line.Day);
            }

            var days = new List<int>();
            int day = 1, now = StartNext(ref day, lost, sleepless);
            foreach (string action in actions)
            {
                days.Add(day);
                now = IsStream(action) ? 3 : now + length(action); // streams only happen at night
                if (now < 3 || sleepless.Remove(day)) continue;
                now = StartNext(ref day, lost, sleepless);
            }
            return day == today && now == part ? days : null;
        }

        /// <summary>Goes on to the next day on which there is time for an action. Returns how much of it is lost.</summary>
        private static int StartNext(ref int day, Dictionary<int, int> lost, HashSet<int> sleepless)
        {
            int time;
            do day++; while (lost.TryGetValue(day, out time) && time >= 3 && !sleepless.Remove(day));
            return time;
        }

        /// <summary>The game tells them apart in the same way.</summary>
        private static bool IsStream(string action) { return action.Contains("_"); }
    }
}
