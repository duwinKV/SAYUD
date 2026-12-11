using System;
using System.IO;
using Microsoft.Win32.TaskScheduler;
using Spectre.Console;

namespace SAYUD_Final
{
    public interface IScheduler
    {
        void Register(Event ev, string username);
        void Remove(int eventId, string username);
    }

    public abstract class Event
    {
        private string _title;
        private DateTime _startTime;
        private DateTime _endTime;

        public int Id { get; set; }
        public string OwnerUsername { get; set; }
        public string Venue { get; set; }

        // who may register (a null rule is ignored, so there is always a rule)
        private Eligibility _rule = new AllResidents();
        public Eligibility Rule
        {
            get { return _rule; }
            set
            {
                if (value != null)
                    _rule = value;
            }
        }

        // shown in the "Eligibility" column; Lupon Hearings and Facility Reservations are not public
        public string GetEligibilityText()
        {
            if (!IsPublic())
                return "-";
            return Rule.GetDescription();
        }

        // a blank title is ignored, so Title stays null until a valid one is given
        public string Title
        {
            get { return _title; }
            set
            {
                if (!string.IsNullOrWhiteSpace(value))
                    _title = value;
            }
        }

        public DateTime StartTime { get { return _startTime; } }
        public DateTime EndTime { get { return _endTime; } }

        // only checks that the end is after the start.
        // "Not in the past" is checked in EventManager, so --remind mode and file loading still work.
        public bool SetSchedule(DateTime start, DateTime end)
        {
            if (end <= start)
                return false;

            _startTime = start;
            _endTime = end;
            return true;
        }

        public bool HasStarted()
        {
            return StartTime <= DateTime.Now;
        }

        // false = citizens cannot see or join it, and nobody can be invited to it
        public virtual bool IsPublic()
        {
            return true;
        }

        public abstract string GetDetails();      // reminder screen (organizer / mayor)
        public abstract string ToFileLine();
        public abstract string GetTypeName();     // "Type" column of the tables
        public abstract string GetExtraInfo();    // "Details" column of the tables

        // citizen view: no organizer details
        public string GetCitizenDetails()
        {
            return "ID " + Id + " | " + Title + "\n" +
                   "Date: " + StartTime.ToString("MMM dd, yyyy") +
                   " | Time: " + FormatTime(StartTime) + " to " + FormatTime(EndTime) + "\n" +
                   "Venue: " + Venue;
        }

        protected string CommonDetails()
        {
            return "ID: " + Id + "\n" +
                   "Title: " + Title + "\n" +
                   "Date: " + StartTime.ToString("MMM dd, yyyy") + "\n" +
                   "Time: " + FormatTime(StartTime) + " to " + FormatTime(EndTime) + "\n" +
                   "Venue: " + Venue;
        }

        // dates are saved as readable text, e.g. 2026-11-14 2:00 PM
        protected string CommonFileFields(string typeLetter)
        {
            return typeLetter + "|" + Id + "|" + OwnerUsername + "|" + Title + "|" + Venue + "|" +
                   ToFileText(StartTime) + "|" + ToFileText(EndTime) + "|" + Rule.GetCode();
        }

        // 12-hour time written by our own code, e.g. 2:00 PM
        public static string FormatTime(DateTime t)
        {
            string ampm = "AM";
            if (t.Hour >= 12)
                ampm = "PM";

            int hour = t.Hour % 12;
            if (hour == 0)
                hour = 12;

            return hour + ":" + t.Minute.ToString("00") + " " + ampm;
        }

        public static string FormatDateTime(DateTime t)
        {
            return t.ToString("MMM dd, yyyy") + ", " + FormatTime(t);
        }

        // date as readable text for the file, e.g. 2026-11-14 2:00 PM
        public static string ToFileText(DateTime t)
        {
            return t.Year + "-" + t.Month.ToString("00") + "-" + t.Day.ToString("00") + " " + FormatTime(t);
        }

        // reads the text written by ToFileText back into a DateTime
        public static DateTime FromFileText(string text)
        {
            string[] parts = text.Split(' ');          // "2026-11-14", "2:00", "PM"
            string[] d = parts[0].Split('-');
            string[] t = parts[1].Split(':');

            int hour = int.Parse(t[0]) % 12;           // 12 becomes 0
            if (parts[2] == "PM")
                hour += 12;

            return new DateTime(int.Parse(d[0]), int.Parse(d[1]), int.Parse(d[2]), hour, int.Parse(t[1]), 0);
        }
    }

    public class BarangayAssembly : Event
    {
        public string Purok { get; set; }
        public int ExpectedAttendees { get; set; }

        public override string GetTypeName()
        {
            return "Barangay Assembly";
        }

        public override string GetExtraInfo()
        {
            return Purok + ", " + ExpectedAttendees + " expected";
        }

        public override string GetDetails()
        {
            return "[Barangay Assembly]\n" + CommonDetails() + "\n" +
                   "Purok: " + Purok + "\n" +
                   "Expected attendees: " + ExpectedAttendees;
        }

        public override string ToFileLine()
        {
            return CommonFileFields("A") + "|" + Purok + "|" + ExpectedAttendees;
        }
    }

    public class LuponHearing : Event
    {
        public string CaseNumber { get; set; }
        public string Complainant { get; set; }
        public string Respondent { get; set; }
        public string HearingStage { get; set; }

        public override bool IsPublic()
        {
            return false;
        }

        private string GetInitials(string fullName)
        {
            string initials = "";
            foreach (string word in fullName.Split(' '))
            {
                if (word.Length > 0)
                    initials += char.ToUpper(word[0]) + ".";
            }
            return initials;
        }

        public override string GetTypeName()
        {
            return "Lupon Hearing";
        }

        // privacy: only the case number and initials are shown
        public override string GetExtraInfo()
        {
            return "Case " + CaseNumber + ", " + GetInitials(Complainant) + " vs. " +
                   GetInitials(Respondent) + ", " + HearingStage;
        }

        public override string GetDetails()
        {
            // privacy: only the case number and initials are shown
            return "[Lupon Hearing]\n" + CommonDetails() + "\n" +
                   "Case No.: " + CaseNumber + "\n" +
                   "Parties: " + GetInitials(Complainant) + " vs. " + GetInitials(Respondent) + "\n" +
                   "Stage: " + HearingStage;
        }

        public override string ToFileLine()
        {
            return CommonFileFields("L") + "|" + CaseNumber + "|" + Complainant + "|" +
                   Respondent + "|" + HearingStage;
        }
    }

    public class CommunityProgram : Event
    {
        public override string GetTypeName()
        {
            return "Community Program";
        }

        public override string GetExtraInfo()
        {
            return "-";
        }

        public override string GetDetails()
        {
            return "[Community Program]\n" + CommonDetails();
        }

        public override string ToFileLine()
        {
            return CommonFileFields("C");
        }
    }

    public class FacilityReservation : Event
    {
        public string RequesterName { get; set; }
        public string Purpose { get; set; }

        public override bool IsPublic()
        {
            return false;
        }

        public override string GetTypeName()
        {
            return "Facility Reservation";
        }

        public override string GetExtraInfo()
        {
            return RequesterName + ", " + Purpose;
        }

        public override string GetDetails()
        {
            return "[Facility Reservation]\n" + CommonDetails() + "\n" +
                   "Requester: " + RequesterName + "\n" +
                   "Purpose: " + Purpose;
        }

        public override string ToFileLine()
        {
            return CommonFileFields("F") + "|" + RequesterName + "|" + Purpose;
        }
    }

    // the chosen activity (Sangguniang Session, Medical Mission, ...) is saved as the title
    public class LguActivity : Event
    {
        public override string GetTypeName()
        {
            return "LGU Activity";
        }

        public override string GetExtraInfo()
        {
            return "-";
        }

        public override string GetDetails()
        {
            return "[LGU Activity]\n" + CommonDetails();
        }

        public override string ToFileLine()
        {
            return CommonFileFields("U");
        }
    }

    // =====================================================================
    //  PASSWORD HASHING (SHA-256, one small method)
    // =====================================================================
    public static class PasswordHasher
    {
        // turns a password into a 64-character hash. The same password always gives the same hash,
        // and the original password cannot be read back from it.
        public static string Hash(string password)
        {
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password));
                string result = "";
                foreach (byte b in bytes)
                    result += b.ToString("x2");
                return result;
            }
        }
    }
     
    // =====================================================================
    //  RESIDENT (the profile of a citizen, saved in the barangay's own file)
    // =====================================================================
    public class Resident
    {
        private int _age;

        public string Username { get; set; }
        public string FullName { get; set; }
        public string Sex { get; set; }
        public string CivilStatus { get; set; }
        public string HouseholdRole { get; set; }
        public string Purok { get; set; }
        public string Address { get; set; }
        public bool IsPwd { get; set; }
        public bool IsSoloParent { get; set; }

        public int Age
        {
            get { return _age; }
            set
            {
                if (value < 1 || value > 120)
                    throw new ArgumentException("Age must be from 1 to 120.");
                _age = value;
            }
        }

        // senior and youth are computed from the age, so they are never typed in
        public bool IsSenior()
        {
            return Age >= 60;
        }

        public bool IsYouth()
        {
            return Age >= 15 && Age <= 30;
        }

        public static string YesNo(bool value)
        {
            if (value)
                return "Yes";
            return "No";
        }

        private string AddTag(string list, string tag)
        {
            if (list != "")
                list += ", ";
            return list + tag;
        }

        public string GetSectors()
        {
            string list = "";
            if (IsSenior()) list = AddTag(list, "Senior Citizen");
            if (IsYouth()) list = AddTag(list, "Youth");
            if (IsPwd) list = AddTag(list, "PWD");
            if (IsSoloParent) list = AddTag(list, "Solo Parent");

            if (list == "")
                return "-";
            return list;
        }

        public string ToFileLine()
        {
            return Username + "|" + FullName + "|" + Age + "|" + Sex + "|" + CivilStatus + "|" +
                   HouseholdRole + "|" + Purok + "|" + Address + "|" + YesNo(IsPwd) + "|" + YesNo(IsSoloParent);
        }
    }

    // =====================================================================
    //  ELIGIBILITY RULES (abstract class + one subclass per rule)
    //  The system checks the citizen's own profile, so nobody has to look at anyone's data.
    // =====================================================================
    public abstract class Eligibility
    {
        public abstract string GetCode();                    // saved in events.txt
        public abstract string GetDescription();             // shown in the tables
        public abstract string GetReason();                  // shown when a citizen is rejected
        public abstract bool IsEligible(Resident resident);

        // turns a saved code back into the right rule
        public static Eligibility FromCode(string code)
        {
            if (code == "SENIOR") return new SeniorCitizens();
            if (code == "YOUTH") return new Youth();
            if (code == "CHILD") return new Children();
            if (code == "WOMEN") return new Women();
            if (code == "PWD") return new PwdOnly();
            if (code == "SOLO") return new SoloParents();
            if (code.StartsWith("PUROK:")) return new PurokOnly(code.Substring(6));
            return new AllResidents();
        }
    }

    public class AllResidents : Eligibility
    {
        public override string GetCode() { return "ALL"; }
        public override string GetDescription() { return "All residents"; }
        public override string GetReason() { return "This event is open to all residents."; }
        public override bool IsEligible(Resident r) { return true; }
    }

    public class SeniorCitizens : Eligibility
    {
        public override string GetCode() { return "SENIOR"; }
        public override string GetDescription() { return "Senior Citizens (60 and above)"; }
        public override string GetReason() { return "This event is for senior citizens (age 60 and above)."; }
        public override bool IsEligible(Resident r) { return r.IsSenior(); }
    }

    public class Youth : Eligibility
    {
        public override string GetCode() { return "YOUTH"; }
        public override string GetDescription() { return "Youth (15 to 30)"; }
        public override string GetReason() { return "This event is for the youth (age 15 to 30)."; }
        public override bool IsEligible(Resident r) { return r.IsYouth(); }
    }

    public class Children : Eligibility
    {
        public override string GetCode() { return "CHILD"; }
        public override string GetDescription() { return "Children (under 15)"; }
        public override string GetReason() { return "This event is for children (under 15)."; }
        public override bool IsEligible(Resident r) { return r.Age < 15; }
    }

    public class Women : Eligibility
    {
        public override string GetCode() { return "WOMEN"; }
        public override string GetDescription() { return "Women"; }
        public override string GetReason() { return "This event is for women."; }
        public override bool IsEligible(Resident r) { return r.Sex == "Female"; }
    }

    public class PwdOnly : Eligibility
    {
        public override string GetCode() { return "PWD"; }
        public override string GetDescription() { return "PWD"; }
        public override string GetReason() { return "This event is for persons with disability (PWD)."; }
        public override bool IsEligible(Resident r) { return r.IsPwd; }
    }

    public class SoloParents : Eligibility
    {
        public override string GetCode() { return "SOLO"; }
        public override string GetDescription() { return "Solo Parents"; }
        public override string GetReason() { return "This event is for solo parents."; }
        public override bool IsEligible(Resident r) { return r.IsSoloParent; }
    }

    public class PurokOnly : Eligibility
    {
        private string _purok;

        public PurokOnly(string purok)
        {
            _purok = purok;
        }

        public override string GetCode() { return "PUROK:" + _purok; }
        public override string GetDescription() { return "Residents of " + _purok; }
        public override string GetReason() { return "This event is for residents of " + _purok + "."; }
        public override bool IsEligible(Resident r) { return r.Purok == _purok; }
    }

    // =====================================================================
    //  USERS (abstract classes + subclasses)
    //  The password is stored only as a SHA-256 hash.
    // =====================================================================
    public abstract class User
    {
        private string _passwordHash;

        public string Username { get; private set; }

        // passwordHash is already hashed (by PasswordHasher when signing up, or read from users.txt)
        protected User(string username, string passwordHash)
        {
            Username = username;
            _passwordHash = passwordHash;
        }

        // the password can be checked but never read from outside (encapsulation)
        public bool CheckPassword(string input)
        {
            return _passwordHash == PasswordHasher.Hash(input);
        }

        public abstract string GetRole();
        public abstract string[] GetMenu();       // each role has its own menu (polymorphism)
        public abstract string ToFileLine();

        // name shown as the organizer of an event (only the barangay official overrides it)
        public virtual string GetOrganizerName()
        {
            return GetRole();
        }

        // barangay of the user; empty for the LGU Representative and the Mayor
        public virtual string GetBarangayName()
        {
            return "";
        }

        protected string CommonFileFields(string typeLetter)
        {
            return typeLetter + "|" + Username + "|" + _passwordHash;
        }
    }

    // users who own events: Barangay Official and LGU Representative share one menu
    public abstract class Organizer : User
    {
        protected Organizer(string username, string passwordHash) : base(username, passwordHash) { }

        public override string[] GetMenu()
        {
            return new string[] { "Add event", "View my events and accepted invites",
                                  "Edit event date and time", "Delete event", "Invite to an event",
                                  "View and respond to invitations",
                                  "View citizens registered in an event", "Search a citizen", "Log out" };
        }
    }

    public class BarangayOfficial : Organizer
    {
        public string BarangayName { get; private set; }

        public BarangayOfficial(string username, string passwordHash, string barangayName)
            : base(username, passwordHash)
        {
            BarangayName = barangayName;
        }

        public override string GetRole() { return "Barangay Official"; }
        public override string GetOrganizerName() { return BarangayName; }
        public override string GetBarangayName() { return BarangayName; }
        public override string ToFileLine() { return CommonFileFields("B") + "|" + BarangayName; }

        // same as the LGU menu, plus the list of residents of this barangay
        public override string[] GetMenu()
        {
            return new string[] { "Add event", "View my events and accepted invites",
                                  "Edit event date and time", "Delete event", "Invite to an event",
                                  "View and respond to invitations",
                                  "View citizens registered in an event", "View barangay residents",
                                  "Search a citizen", "Log out" };
        }
    }

    public class LguRepresentative : Organizer
    {
        public LguRepresentative(string username, string passwordHash) : base(username, passwordHash) { }

        public override string GetRole() { return "LGU Representative"; }
        public override string ToFileLine() { return CommonFileFields("L"); }
    }

    public class Mayor : User
    {
        public Mayor(string username, string passwordHash) : base(username, passwordHash) { }

        public override string GetRole() { return "Mayor"; }
        public override string ToFileLine() { return CommonFileFields("M"); }

        public override string[] GetMenu()
        {
            return new string[] { "View all events with details", "View attendance chart",
                                  "View and respond to invitations", "View my accepted events",
                                  "Search a citizen", "Log out" };
        }
    }

    public class Citizen : User
    {
        public string BarangayName { get; private set; }

        public Citizen(string username, string passwordHash, string barangayName)
            : base(username, passwordHash)
        {
            BarangayName = barangayName;
        }

        public override string GetRole() { return "Citizen"; }
        public override string GetBarangayName() { return BarangayName; }
        public override string ToFileLine() { return CommonFileFields("C") + "|" + BarangayName; }

        public override string[] GetMenu()
        {
            return new string[] { "View all events", "Register for an event",
                                  "View my registered events", "View my profile",
                                  "Search a citizen", "Log out" };
        }
    }

    //  ONE RECORD FOR INVITATIONS AND REGISTRATIONS
    //  Status: "Pending" (invited), "Accepted" (invite accepted), "Registered" (citizen joined)
    //  Pending has no reminder. Accepted and Registered both get one.
    public class Participation
    {
        public int EventId { get; set; }
        public string Username { get; set; }
        public string Status { get; set; }
    }

    public class WindowsScheduler : IScheduler
    {
        private string TaskName(int eventId, string username)
        {
            return "EventReminder_" + eventId + "_" + username;
        }

        public void Register(Event ev, string username)
        {
            using (TaskService ts = new TaskService())
            {
                TaskDefinition td = ts.NewTask();
                td.RegistrationInfo.Description = ev.Title + " (reminder for " + username + ")";
                td.Settings.StartWhenAvailable = true;
                td.Settings.DisallowStartIfOnBatteries = false;
                td.Settings.StopIfGoingOnBatteries = false;
                td.Principal.LogonType = TaskLogonType.InteractiveToken;   // run as the logged-in user

                td.Triggers.Add(new TimeTrigger(ev.StartTime));                          // WHEN
                td.Actions.Add(new ExecAction(Environment.ProcessPath,                   // WHAT
                                              "--remind " + ev.Id + " " + username,
                                              AppContext.BaseDirectory));

                ts.RootFolder.RegisterTaskDefinition(TaskName(ev.Id, username), td);

                // make sure Windows really created it
                if (ts.GetTask(TaskName(ev.Id, username)) == null)
                    throw new InvalidOperationException("Windows did not create the task " + TaskName(ev.Id, username) + ".");
            }
        }

        public void Remove(int eventId, string username)
        {
            using (TaskService ts = new TaskService())
            {
                ts.RootFolder.DeleteTask(TaskName(eventId, username), false);
            }
        }
    }

    public class VenueChecker
    {
        // returns the conflicting event, or null if there is none
        public Event FindConflict(Event[] events, int count, string venue, DateTime start, DateTime end, int skipId)
        {
            for (int i = 0; i < count; i++)
            {
                Event existing = events[i];

                if (existing.Id == skipId)
                    continue;   // skip itself when editing

                bool sameVenue = existing.Venue.ToLower() == venue.ToLower();
                bool overlap = start < existing.EndTime && existing.StartTime < end;

                if (sameVenue && overlap)
                    return existing;
            }
            return null;
        }
    }


    //  FileManager holds the StreamWriter / StreamReader code once.
    //  Each manager only says how to turn a record into a line and back.
    public abstract class FileManager
    {
        private string _path;

        protected FileManager(string fileName)
        {
            _path = Path.Combine(AppContext.BaseDirectory, fileName);
        }

        public abstract int Count { get; }
        protected abstract string GetLine(int index);
        protected abstract void ParseLine(string line);

        protected void Save()
        {
            using (StreamWriter writer = new StreamWriter(_path))
            {
                for (int i = 0; i < Count; i++)
                    writer.WriteLine(GetLine(i));
            }
        }

        protected void Load()
        {
            if (!File.Exists(_path))
                return;   // first run: no file yet

            try
            {
                using (StreamReader reader = new StreamReader(_path))
                {
                    string line = reader.ReadLine();
                    while (line != null)
                    {
                        if (line.Trim() != "")
                            ParseLine(line);
                        line = reader.ReadLine();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Could not read " + _path + ": " + ex.Message);
            }
        }
    }

    public class UserManager : FileManager
    {
        private User[] _users = new User[500];
        private int _count = 0;

        public UserManager() : base("users.txt")
        {
            Load();
        }

        public override int Count { get { return _count; } }

        public User GetAt(int index)
        {
            return _users[index];
        }

        public User Find(string username)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_users[i].Username.ToLower() == username.ToLower())
                    return _users[i];
            }
            return null;
        }

        // used for the single LGU Representative and the single Mayor
        public User FindByRole(string role)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_users[i].GetRole() == role)
                    return _users[i];
            }
            return null;
        }

        // returns an error message, or null if it worked
        public string SignUp(User newUser)
        {
            if (_count == _users.Length)
                return "The user list is full.";

            if (Find(newUser.Username) != null)
                return "Username already taken.";

            string role = newUser.GetRole();

            if (role == "LGU Representative" && FindByRole(role) != null)
                return "An LGU Representative already exists.";

            if (role == "Mayor" && FindByRole(role) != null)
                return "A Mayor already exists.";

            if (role == "Barangay Official")
            {
                for (int i = 0; i < _count; i++)
                {
                    if (_users[i].GetRole() == role &&
                        _users[i].GetOrganizerName().ToLower() == newUser.GetOrganizerName().ToLower())
                        return newUser.GetOrganizerName() + " already has a Barangay Official.";
                }
            }

            _users[_count] = newUser;
            _count++;
            Save();
            return null;
        }

        // returns the user, or null if the username or password is wrong
        public User Login(string username, string password)
        {
            User user = Find(username);
            if (user == null || !user.CheckPassword(password))
                return null;
            return user;
        }

        protected override string GetLine(int index)
        {
            return _users[index].ToFileLine();
        }

        protected override void ParseLine(string line)
        {
            string[] p = line.Split('|');
            User user = null;

            if (p[0] == "B") user = new BarangayOfficial(p[1], p[2], p[3]);
            else if (p[0] == "L") user = new LguRepresentative(p[1], p[2]);
            else if (p[0] == "M") user = new Mayor(p[1], p[2]);
            else if (p[0] == "C") user = new Citizen(p[1], p[2], p[3]);

            if (user != null)
            {
                _users[_count] = user;
                _count++;
            }
        }
    }

    public class ParticipationManager : FileManager
    {
        private Participation[] _items = new Participation[2000];
        private int _count = 0;

        public ParticipationManager() : base("participation.txt")
        {
            Load();
        }

        public override int Count { get { return _count; } }

        public Participation GetAt(int index)
        {
            return _items[index];
        }

        public Participation Find(int eventId, string username)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_items[i].EventId == eventId && _items[i].Username == username)
                    return _items[i];
            }
            return null;
        }

        public int CountPending(string username)
        {
            int total = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_items[i].Username == username && _items[i].Status == "Pending")
                    total++;
            }
            return total;
        }

        public int CountRegistered(int eventId)
        {
            int total = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_items[i].EventId == eventId && _items[i].Status == "Registered")
                    total++;
            }
            return total;
        }

        // returns an error message, or null if it worked
        public string Add(int eventId, string username, string status)
        {
            if (_count == _items.Length)
                return "The list is full.";

            if (Find(eventId, username) != null)
            {
                if (status == "Registered")
                    return "You are already registered.";
                return "That user was already invited to this event.";
            }

            Participation item = new Participation();
            item.EventId = eventId;
            item.Username = username;
            item.Status = status;

            _items[_count] = item;
            _count++;
            Save();
            return null;
        }

        public void SetStatus(Participation item, string status)
        {
            item.Status = status;
            Save();
        }

        public void Remove(int eventId, string username)
        {
            for (int i = _count - 1; i >= 0; i--)
            {
                if (_items[i].EventId == eventId && _items[i].Username == username)
                    RemoveAt(i);
            }
            Save();
        }

        public void RemoveByEvent(int eventId)
        {
            for (int i = _count - 1; i >= 0; i--)
            {
                if (_items[i].EventId == eventId)
                    RemoveAt(i);
            }
            Save();
        }

        private void RemoveAt(int index)
        {
            for (int i = index; i < _count - 1; i++)
                _items[i] = _items[i + 1];

            _count--;
            _items[_count] = null;
        }

        protected override string GetLine(int index)
        {
            return _items[index].EventId + "|" + _items[index].Username + "|" + _items[index].Status;
        }

        protected override void ParseLine(string line)
        {
            string[] p = line.Split('|');
            Participation item = new Participation();
            item.EventId = int.Parse(p[0]);
            item.Username = p[1];
            item.Status = p[2];

            _items[_count] = item;
            _count++;
        }
    }

    // =====================================================================
    //  RESIDENTS: each barangay has its own resident file (for example Lahug_residents.txt)
    //  FileManager does the StreamWriter / StreamReader work, so the file name is the only difference.
    //  500 residents per barangay can never be reached before the 500-user limit of users.txt.
    // =====================================================================
    public class ResidentManager : FileManager
    {
        private Resident[] _items = new Resident[500];
        private int _count = 0;

        public ResidentManager(string barangayName)
            : base(barangayName.Replace("Barangay ", "") + "_residents.txt")
        {
            Load();
        }

        public override int Count { get { return _count; } }

        public Resident GetAt(int index)
        {
            return _items[index];
        }

        public Resident Find(string username)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_items[i].Username.ToLower() == username.ToLower())
                    return _items[i];
            }
            return null;
        }

        // returns an error message, or null if it worked
        public string Add(Resident resident)
        {
            if (_count == _items.Length)
                return "The resident list is full.";

            _items[_count] = resident;
            _count++;
            Save();
            return null;
        }

        protected override string GetLine(int index)
        {
            return _items[index].ToFileLine();
        }

        protected override void ParseLine(string line)
        {
            string[] p = line.Split('|');
            Resident r = new Resident();
            r.Username = p[0];
            r.FullName = p[1];
            r.Age = int.Parse(p[2]);
            r.Sex = p[3];
            r.CivilStatus = p[4];
            r.HouseholdRole = p[5];
            r.Purok = p[6];
            r.Address = p[7];
            r.IsPwd = (p[8] == "Yes");
            r.IsSoloParent = (p[9] == "Yes");

            _items[_count] = r;
            _count++;
        }
    }

    // =====================================================================
    //  BARANGAY: fixed list of barangays; each one owns its resident list
    // =====================================================================
    public class Barangay
    {
        public static string[] Names = new string[] { "Barangay Luz", "Barangay Lahug", "Barangay Mabolo",
                                                      "Barangay Hipodromo", "Barangay Kasambagan" };
        public static string[] Puroks = new string[] { "Purok 1", "Purok 2", "Purok 3", "Purok 4", "Purok 5" };

        public string Name { get; private set; }
        public ResidentManager Residents { get; private set; }

        public Barangay(string name)
        {
            Name = name;
            Residents = new ResidentManager(name);
        }
    }

    public class EventManager : FileManager
    {
        private Event[] _events = new Event[100];
        private int _count = 0;
        private int _nextId = 1;
        private VenueChecker _checker;
        private IScheduler _scheduler;
        private ParticipationManager _participants;

        public EventManager(VenueChecker checker, IScheduler scheduler, ParticipationManager participants)
            : base("events.txt")
        {
            _checker = checker;
            _scheduler = scheduler;
            _participants = participants;
            Load();
        }

        public override int Count { get { return _count; } }

        public Event GetAt(int index)
        {
            return _events[index];
        }

        private int FindIndex(int id)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_events[i].Id == id)
                    return i;
            }
            return -1;
        }

        public Event FindById(int id)
        {
            int index = FindIndex(id);
            if (index == -1)
                return null;
            return _events[index];
        }

        private string ConflictMessage(Event conflict)
        {
            return conflict.Venue + " is already reserved on " +
                   Event.FormatDateTime(conflict.StartTime) + " to " +
                   Event.FormatTime(conflict.EndTime) + ".";
        }

        // keep = true: give every task the new time (edit).  keep = false: only remove them (delete).
        // Who has a task: the owner, everyone who accepted, and every registered citizen.
        private void ChangeReminders(Event ev, bool keep)
        {
            _scheduler.Remove(ev.Id, ev.OwnerUsername);
            if (keep)
                _scheduler.Register(ev, ev.OwnerUsername);

            for (int i = 0; i < _participants.Count; i++)
            {
                Participation p = _participants.GetAt(i);
                if (p.EventId == ev.Id && p.Status != "Pending")
                {
                    _scheduler.Remove(ev.Id, p.Username);
                    if (keep)
                        _scheduler.Register(ev, p.Username);
                }
            }
        }

        // each method returns an error message, or null if it worked
        public string Add(Event ev)
        {
            if (_count == _events.Length)
                return "The event list is full.";

            if (ev.StartTime <= DateTime.Now)
                return "Start must be in the future.";

            Event conflict = _checker.FindConflict(_events, _count, ev.Venue, ev.StartTime, ev.EndTime, 0);
            if (conflict != null)
                return ConflictMessage(conflict);

            ev.Id = _nextId;
            _scheduler.Register(ev, ev.OwnerUsername);   // Windows first, then save

            _nextId++;
            _events[_count] = ev;
            _count++;
            Save();
            return null;
        }

        public string UpdateSchedule(string requester, int id, DateTime start, DateTime end)
        {
            Event ev = FindById(id);
            if (ev == null)
                return "No event found with ID " + id + ".";

            if (ev.OwnerUsername != requester)
                return "You can only edit your own events.";

            if (start <= DateTime.Now)
                return "Start must be in the future.";

            if (end <= start)
                return "End must be after start.";

            Event conflict = _checker.FindConflict(_events, _count, ev.Venue, start, end, ev.Id);
            if (conflict != null)
                return ConflictMessage(conflict);

            DateTime oldStart = ev.StartTime;
            DateTime oldEnd = ev.EndTime;
            ev.SetSchedule(start, end);

            try
            {
                ChangeReminders(ev, true);
            }
            catch (Exception ex)
            {
                ev.SetSchedule(oldStart, oldEnd);   // undo the change
                return "Could not update the reminders. " + ex.Message;
            }

            Save();
            return null;
        }

        public string Delete(string requester, int id)
        {
            int index = FindIndex(id);
            if (index == -1)
                return "No event found with ID " + id + ".";

            Event ev = _events[index];
            if (ev.OwnerUsername != requester)
                return "You can only delete your own events.";

            ChangeReminders(ev, false);                                 // needs the participation records, so do it first
            _participants.RemoveByEvent(id);

            for (int i = index; i < _count - 1; i++)
                _events[i] = _events[i + 1];

            _count--;
            _events[_count] = null;
            Save();
            return null;
        }

        protected override string GetLine(int index)
        {
            return _events[index].ToFileLine();
        }

        // the first letter tells which subclass to create
        protected override void ParseLine(string line)
        {
            string[] p = line.Split('|');
            Event ev = null;

            if (p[0] == "A")
            {
                BarangayAssembly a = new BarangayAssembly();
                a.Purok = p[8];
                a.ExpectedAttendees = int.Parse(p[9]);
                ev = a;
            }
            else if (p[0] == "L")
            {
                LuponHearing l = new LuponHearing();
                l.CaseNumber = p[8];
                l.Complainant = p[9];
                l.Respondent = p[10];
                l.HearingStage = p[11];
                ev = l;
            }
            else if (p[0] == "C")
            {
                ev = new CommunityProgram();
            }
            else if (p[0] == "F")
            {
                FacilityReservation f = new FacilityReservation();
                f.RequesterName = p[8];
                f.Purpose = p[9];
                ev = f;
            }
            else if (p[0] == "U")
            {
                ev = new LguActivity();
            }

            if (ev == null)
                return;

            ev.Id = int.Parse(p[1]);
            ev.OwnerUsername = p[2];
            ev.Title = p[3];
            ev.Venue = p[4];
            ev.Rule = Eligibility.FromCode(p[7]);
            ev.SetSchedule(Event.FromFileText(p[5]), Event.FromFileText(p[6]));

            _events[_count] = ev;
            _count++;
            if (ev.Id >= _nextId)
                _nextId = ev.Id + 1;
        }
    }

    public class Program
    {
        private static UserManager _users;
        private static EventManager _events;
        private static ParticipationManager _participants;
        private static IScheduler _scheduler;
        private static Barangay[] _barangays;
        private static User _currentUser;     // null while nobody is logged in

        static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;   // so the banner blocks display correctly

            _users = new UserManager();
            _participants = new ParticipationManager();
            _scheduler = new WindowsScheduler();

            _barangays = new Barangay[Barangay.Names.Length];
            for (int i = 0; i < Barangay.Names.Length; i++)
                _barangays[i] = new Barangay(Barangay.Names[i]);

            _events = new EventManager(new VenueChecker(), _scheduler, _participants);

            if (args.Length == 3 && args[0] == "--remind")
                ShowReminder(args[1], args[2]);      // launched by Windows Task Scheduler
            else
                RunStartMenu();                      // launched by the user
        }

        static void ShowBanner()
        {
            string[] art =
            {
                " ████   ███   █   █  █   █  ████ ",
                "█      █   █   █ █   █   █  █   █",
                " ███   █████    █    █   █  █   █",
                "    █  █   █    █    █   █  █   █",
                "████   █   █    █     ███   ████ "
            };

            //           Console.ForegroundColor = ConsoleColor.Cyan;
            foreach (string line in art)
                Console.WriteLine(line);
            Console.ResetColor();
            Console.WriteLine("\nMeeting/Event Scheduler & Monitoring System");
        }

        static void ShowScreen(string title)
        {
            ShowScreen(title, false);
        }

        // clears the screen, then shows: banner or short title, who is logged in, and the screen name
        static void ShowScreen(string title, bool withBanner)
        {
            string thick = new string('=', 50);
            string thin = new string('-', 50);

            Console.Clear();

            if (withBanner)
                ShowBanner();
            else
                Console.WriteLine("SAYUD | Events Management & Monitoring System");

            Console.WriteLine(thick);

            if (_currentUser != null)
            {
                string info = _currentUser.GetRole() + " | " + _currentUser.Username;
                if (_currentUser.GetBarangayName() != "")
                    info += " | " + _currentUser.GetBarangayName();
                Console.WriteLine(info);
                Console.WriteLine(thick);
            }

            Console.WriteLine(title);
            Console.WriteLine(thin);
            Console.WriteLine();
        }

        // keeps the result on screen until a key is pressed
        static void Pause()
        {
            Console.WriteLine("\nPress any key to continue...");
            Console.ReadKey(true);
        }


        //Spectre.Console
        //  mode: "own" (my events), "invited" (accepted invites),
        //        "mayor" (all details), "citizen" (no organizer details
        static Table NewEventTable(string mode)
        {
            Table table = new Table();
            table.Border = TableBorder.Square;

            table.AddColumn("ID");
            if (mode != "citizen")
                table.AddColumn("Type");
            table.AddColumn("Title");
            table.AddColumn("Date");
            table.AddColumn("Time");
            table.AddColumn("Venue");
            if (mode == "citizen")
                table.AddColumn("Organizer");
            table.AddColumn("Eligibility");
            if (mode != "citizen")
                table.AddColumn("Details");
            if (mode == "invited" || mode == "mayor")
                table.AddColumn("Organizer");
            if (mode == "mayor")
            {
                table.AddColumn("Registered");
                table.AddColumn("Invited");
            }
            return table;
        }

        static void AddEventRow(Table table, Event ev, string mode)
        {
            string id = ev.Id.ToString();
            string date = ev.StartTime.ToString("MMM dd, yyyy");
            string time = Event.FormatTime(ev.StartTime) + " - " + Event.FormatTime(ev.EndTime);
            string eligibility = ev.GetEligibilityText();

            if (mode == "citizen")
                AddRow(table, id, ev.Title, date, time, ev.Venue,
                       _users.Find(ev.OwnerUsername).GetOrganizerName(), eligibility);
            else if (mode == "own")
                AddRow(table, id, ev.GetTypeName(), ev.Title, date, time, ev.Venue, eligibility, ev.GetExtraInfo());
            else if (mode == "invited")
                AddRow(table, id, ev.GetTypeName(), ev.Title, date, time, ev.Venue, eligibility, ev.GetExtraInfo(),
                       OrganizerLabel(ev));
            else
                AddRow(table, id, ev.GetTypeName(), ev.Title, date, time, ev.Venue, eligibility, ev.GetExtraInfo(),
                       OrganizerLabel(ev), _participants.CountRegistered(ev.Id).ToString(), InvitedList(ev.Id));
        }

        // square brackets mean formatting in Spectre.Console, so every cell is escaped first
        static void AddRow(Table table, params string[] cells)
        {
            for (int i = 0; i < cells.Length; i++)
                cells[i] = Markup.Escape(cells[i]);

            table.AddRow(cells);
        }

        static void ShowReminder(string idText, string username)
        {
            Console.WriteLine("***************************************");
            Console.WriteLine("          EVENT REMINDER");
            Console.WriteLine("***************************************");
            Console.WriteLine("Hello, " + username + "!\n");

            try
            {
                Event ev = _events.FindById(int.Parse(idText));
                User user = _users.Find(username);

                if (ev == null)
                    Console.WriteLine("This event no longer exists.");
                else if (user != null && user.GetRole() == "Citizen")
                    Console.WriteLine(ev.GetCitizenDetails());
                else
                    Console.WriteLine(ev.GetDetails());

                Console.Beep();
            }
            catch (Exception ex)
            {
                Console.WriteLine("Could not show the reminder: " + ex.Message);
            }

            Console.WriteLine("\nPress any key to close...");
            Console.ReadKey();
        }

        static void RunStartMenu()
        {
            bool running = true;

            while (running)
            {
                ShowScreen("START MENU", true);
                Console.WriteLine("1. Log in");
                Console.WriteLine("2. Sign up");
                Console.WriteLine("3. Exit");
                Console.Write("Choose: ");
                string choice = Console.ReadLine();

                try
                {
                    if (choice == "1")
                    {
                        LogIn();
                    }
                    else if (choice == "2")
                    {
                        SignUp();
                        Pause();
                    }
                    else if (choice == "3")
                    {
                        running = false;
                    }
                    else
                    {
                        Console.WriteLine("Invalid choice.");
                        Pause();
                    }
                }
                catch (FormatException)
                {
                    Console.WriteLine("Error: Invalid input. Please check the number or date you entered.");
                    Pause();
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Error: " + ex.Message);
                    Pause();
                }
            }
        }

        static void SignUp()
        {
            string[] roles = { "Barangay Official", "LGU Representative", "Mayor", "Citizen" };
            string role = AskChoice("SIGN UP", "", "Role:", roles);

            ShowScreen("SIGN UP: " + role);

            // officials and citizens choose their barangay from the fixed list
            string barangay = "";
            if (role == "Barangay Official" || role == "Citizen")
            {
                barangay = AskChoice("SIGN UP: " + role, "", "Choose your barangay:", Barangay.Names);
            }

            Resident resident = null;
            if (role == "Citizen")
            {
                resident = ReadResident(barangay);
                if (resident == null)
                    return;

                ShowScreen("SIGN UP: Citizen");
                Console.WriteLine("Details confirmed. Now create your login.\n");
            }

            string username = ReadField("Username: ");
            foreach (char c in username)
            {
                if (!char.IsLetterOrDigit(c) && c != '_')
                {
                    Console.WriteLine("Error: Username can only contain letters, numbers, and underscore.");
                    return;
                }
            }
            string password = ReadPassword("Password: ");
            string hash = PasswordHasher.Hash(password);       // only the hash is saved

            User newUser;
            if (role == "Barangay Official")
                newUser = new BarangayOfficial(username, hash, barangay);
            else if (role == "LGU Representative")
                newUser = new LguRepresentative(username, hash);
            else if (role == "Mayor")
                newUser = new Mayor(username, hash);
            else
                newUser = new Citizen(username, hash, barangay);

            string error = _users.SignUp(newUser);
            if (error != null)
            {
                Console.WriteLine("\nError: " + error);
                return;
            }

            // a citizen is also added to the resident list of the chosen barangay
            if (role == "Citizen")
            {
                resident.Username = username;
                FindBarangay(barangay).Residents.Add(resident);
                Console.WriteLine("\nAccount created. You are now listed in the " + barangay + " resident list.");
            }
            else
            {
                Console.WriteLine("\nAccount created. You can now log in.");
            }
        }

        static void LogIn()
        {
            ShowScreen("LOG IN");
            Console.Write("Username: ");
            string username = Console.ReadLine();
            string password = ReadPassword("Password: ");

            User user = _users.Login(username, password);
            if (user == null)
            {
                Console.WriteLine("Error: Invalid username or password.");
                Pause();
                return;
            }

            _currentUser = user;
            RunMenu(user);
            _currentUser = null;      // logged out
        }

        static void RunMenu(User user)
        {
            string[] menu = user.GetMenu();
            bool loggedIn = true;

            while (loggedIn)
            {
                ShowScreen(user.GetRole().ToUpper() + " MENU", true);

                int pending = _participants.CountPending(user.Username);
                if (pending > 0)
                    Console.WriteLine("You have " + pending + " pending invitation(s). " +
                                      "Choose \"View and respond to invitations\".\n");

                for (int i = 0; i < menu.Length; i++)
                    Console.WriteLine((i + 1) + ". " + menu[i]);
                Console.Write("Choose: ");

                try
                {
                    int number = int.Parse(Console.ReadLine());
                    string action = "";
                    if (number >= 1 && number <= menu.Length)
                        action = menu[number - 1];

                    if (action == "Log out")
                    {
                        loggedIn = false;
                    }
                    else
                    {
                        RunAction(user, action);
                        Pause();
                    }
                }
                catch (FormatException)
                {
                    Console.WriteLine("Error: Invalid input. Please check the number or date you entered.");
                    Pause();
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Error: " + ex.Message);
                    Pause();
                }
            }
        }

        static void RunAction(User user, string action)
        {
            if (action == "Add event") AddEvent(user);
            else if (action == "View my events and accepted invites") ViewMyEvents(user);
            else if (action == "Edit event date and time") EditEvent(user);
            else if (action == "Delete event") DeleteEvent(user);
            else if (action == "Invite to an event") InviteToEvent(user);
            else if (action == "View and respond to invitations") RespondToInvitations(user);
            else if (action == "View citizens registered in an event") ViewRegisteredCitizens(user);
            else if (action == "View all events with details") ViewAllEventsForMayor();
            else if (action == "View attendance chart") ViewAttendanceChart();
            else if (action == "View my accepted events")
            {
                ShowScreen("MY ACCEPTED EVENTS");
                ViewAcceptedInvites(user);
            }
            else if (action == "View all events") ViewAllEventsForCitizen(user);
            else if (action == "Register for an event") RegisterForEvent(user);
            else if (action == "View my registered events")
            {
                ShowScreen("MY REGISTERED EVENTS");
                ViewRegisteredEvents(user.Username);
            }
            else if (action == "View barangay residents") ViewBarangayResidents(user);
            else if (action == "View my profile") ViewMyProfile(user);
            else if (action == "Search a citizen") SearchCitizen();
            else Console.WriteLine("Invalid choice.");
        }

        //  BARANGAY OFFICIAL AND LGU REPRESENTATIVE ACTIONS
        static void AddEvent(User user)
        {
            ShowScreen("ADD EVENT");

            Event ev;
            if (user.GetRole() == "Barangay Official")
                ev = ChooseBarangayEvent();
            else
                ev = ChooseLguEvent();

            if (ev == null)
                return;

            ShowScreen("ADD EVENT: " + ev.Title);
            ev.OwnerUsername = user.Username;
            ev.Venue = ReadField("Venue: ");

            // Lupon Hearings and Facility Reservations are not public, so they have no eligibility
            if (ev.IsPublic())
            {
                Eligibility rule = ChooseEligibility(ev.Rule);
                if (rule == null)
                    return;
                ev.Rule = rule;
            }


            DateTime start = ReadDateTime("Start");
            DateTime end = ReadDateTime("End");

            if (!ev.SetSchedule(start, end))
            {
                Console.WriteLine("Error: End must be after start.");
                return;
            }

            string error = _events.Add(ev);
            if (error == null)
                Console.WriteLine("\nEvent saved. ID = " + ev.Id + "\nReminder scheduled in Windows Task Scheduler (task: EventReminder_" + ev.Id + "_" + user.Username + ").");
            else
                Console.WriteLine("\nError: " + error);
        }

        // creates the chosen barangay event and asks for its extra fields
        static Event ChooseBarangayEvent()
        {
            Console.WriteLine("Choose event:");
            string[] types = { "Barangay Assembly", "Lupon Hearing", "Community Program", "Facility Reservation" };
            string type = ChooseFromList(types);

            if (type == "Barangay Assembly")
            {
                ShowScreen("ADD EVENT: " + type);
                BarangayAssembly a = new BarangayAssembly();
                a.Title = type;
                a.Purok = ReadField("Purok/zone: ");
                Console.Write("Expected attendees: ");
                a.ExpectedAttendees = int.Parse(Console.ReadLine());
                return a;
            }
            else if (type == "Lupon Hearing")
            {
                ShowScreen("ADD EVENT: " + type);
                LuponHearing l = new LuponHearing();
                l.Title = type;
                l.CaseNumber = ReadField("Case number: ");
                l.Complainant = ReadField("Complainant: ");
                l.Respondent = ReadField("Respondent: ");
                Console.WriteLine("Hearing stage:");
                string[] stages = { "Mediation", "Conciliation", "Arbitration" };
                l.HearingStage = ChooseFromList(stages);
                if (l.HearingStage == null)
                    return null;
                return l;
            }
            else if (type == "Community Program")
            {
                // sub menu: the chosen activity becomes the title
                ShowScreen("ADD EVENT: " + type);
                string[] programs = { "Clean-up Drive", "Livelihood Training", "Feeding Program",
                                      "Vaccination / Health Drive", "Fiesta / Sports Event" };
                string name = ChooseFromList(programs);
                if (name == null)
                    return null;

                CommunityProgram c = new CommunityProgram();
                c.Title = name;
                c.Rule = SuggestedRule(name);
                return c;
            }
            else if (type == "Facility Reservation")
            {
                ShowScreen("ADD EVENT: " + type);
                FacilityReservation f = new FacilityReservation();
                f.Title = type;
                f.RequesterName = ReadField("Requester name: ");
                f.Purpose = ReadField("Purpose: ");
                return f;
            }

            return null;
        }

        static Event ChooseLguEvent()
        {
            Console.WriteLine("Choose event:");
            string[] activities = { "Sangguniang Session", "Disaster Preparedness Drill",
                                    "Medical Mission", "Relief and Cash Assistance Distribution" };
            string name = ChooseFromList(activities);
            if (name == null)
                return null;

            LguActivity activity = new LguActivity();
            activity.Title = name;
            return activity;
        }

        static void ViewMyEvents(User user)
        {
            ShowScreen("MY EVENTS");
            Table table = NewEventTable("own");
            bool any = false;

            for (int i = 0; i < _events.Count; i++)
            {
                Event ev = _events.GetAt(i);
                if (ev.OwnerUsername == user.Username)
                {
                    AddEventRow(table, ev, "own");
                    any = true;
                }
            }

            if (any)
                AnsiConsole.Write(table);
            else
                Console.WriteLine("None.");

            Console.WriteLine("\nACCEPTED INVITES");
            ViewAcceptedInvites(user);
        }

        static void EditEvent(User user)
        {
            ShowScreen("EDIT EVENT DATE AND TIME");
            if (!ListOwnEvents(user))
                return;
            Console.Write("Event ID: ");
            int id = int.Parse(Console.ReadLine());

            DateTime start = ReadDateTime("New start");
            DateTime end = ReadDateTime("New end");

            string error = _events.UpdateSchedule(user.Username, id, start, end);
            if (error == null)
                Console.WriteLine("\nEvent updated. Reminders updated in Windows Task Scheduler.");
            else
                Console.WriteLine("\nError: " + error);
        }

        static void DeleteEvent(User user)
        {
            ShowScreen("DELETE EVENT");
            if (!ListOwnEvents(user))
                return;
            Console.Write("Event ID: ");
            int id = int.Parse(Console.ReadLine());

            string error = _events.Delete(user.Username, id);
            if (error == null)
                Console.WriteLine("\nEvent deleted. Its reminders, invitations, and registrations were removed.");
            else
                Console.WriteLine("\nError: " + error);
        }

        static void InviteToEvent(User user)
        {
            ShowScreen("INVITE TO AN EVENT");
            if (!ListOwnEvents(user))
                return;
            Console.Write("Event ID: ");
            int id = int.Parse(Console.ReadLine());

            Event ev = _events.FindById(id);
            if (ev == null)
            {
                Console.WriteLine("No event found with ID " + id + ".");
                return;
            }
            if (ev.OwnerUsername != user.Username)
            {
                Console.WriteLine("You can only invite to your own events.");
                return;
            }
            if (!ev.IsPublic())
            {
                Console.WriteLine("Lupon Hearings and Facility Reservations cannot be invited to.");
                return;
            }
            if (ev.HasStarted())
            {
                Console.WriteLine("This event has already started.");
                return;
            }

            // Barangay Officials invite the LGU or Mayor. The LGU invites a barangay or the Mayor.
            string[] targets = { "LGU Representative", "Mayor" };
            if (user.GetRole() == "LGU Representative")
                targets = new string[] { "A specific barangay", "Mayor" };

            ShowScreen("INVITE TO: " + ev.Title + " (ID " + ev.Id + ")");
            Console.WriteLine("Invite:");
            string target = ChooseFromList(targets);
            if (target == null)
                return;

            User invitee;
            if (target == "A specific barangay")
                invitee = ChooseBarangayOfficial();
            else
                invitee = _users.FindByRole(target);

            if (invitee == null)
            {
                Console.WriteLine("No account found for that choice.");
                return;
            }

            string error = _participants.Add(ev.Id, invitee.Username, "Pending");
            if (error == null)
                Console.WriteLine("\nInvitation sent to " + invitee.GetOrganizerName() + ".");
            else
                Console.WriteLine("\nError: " + error);
        }

        // the LGU Representative picks which barangay to invite
        static User ChooseBarangayOfficial()
        {
            Console.WriteLine("\nBarangays:");
            string name = ChooseFromList(Barangay.Names);
            if (name == null)
                return null;

            for (int i = 0; i < _users.Count; i++)
            {
                User u = _users.GetAt(i);
                if (u.GetRole() == "Barangay Official" && u.GetBarangayName() == name)
                    return u;
            }
            return null;      // that barangay has no official account yet
        }

        static void ViewRegisteredCitizens(User user)
        {
            ShowScreen("CITIZENS REGISTERED IN AN EVENT");
            if (!ListOwnEvents(user))
                return;
            Console.Write("Event ID: ");
            int id = int.Parse(Console.ReadLine());

            Event ev = _events.FindById(id);
            if (ev == null)
            {
                Console.WriteLine("No event found with ID " + id + ".");
                return;
            }
            if (ev.OwnerUsername != user.Username)
            {
                Console.WriteLine("You can only view the registrations of your own events.");
                return;
            }

            ShowScreen("CITIZENS REGISTERED IN: " + ev.Title + " (ID " + ev.Id + ")");

            // Barangay Official: username, name, age, purok.  LGU Representative: name and barangay only.
            bool isOfficial = (user.GetRole() == "Barangay Official");

            Table table = new Table();
            table.Border = TableBorder.Square;
            table.AddColumn("#");
            if (isOfficial)
            {
                table.AddColumn("Username");
                table.AddColumn("Name");
                table.AddColumn("Age");
                table.AddColumn("Purok");
            }
            else
            {
                table.AddColumn("Name");
                table.AddColumn("Barangay");
            }

            int number = 0;
            for (int i = 0; i < _participants.Count; i++)
            {
                Participation p = _participants.GetAt(i);
                if (p.EventId == id && p.Status == "Registered")
                {
                    number++;
                    User citizen = _users.Find(p.Username);
                    Resident r = FindResident(citizen);

                    string name = "-";
                    string age = "-";
                    string purok = "-";
                    if (r != null)
                    {
                        name = r.FullName;
                        age = r.Age.ToString();
                        purok = r.Purok;
                    }

                    if (isOfficial)
                        AddRow(table, number.ToString(), p.Username, name, age, purok);
                    else
                        AddRow(table, number.ToString(), name, citizen.GetBarangayName());
                }
            }

            if (number == 0)
                Console.WriteLine("No registered citizens yet.");
            else
                AnsiConsole.Write(table);

            Console.WriteLine("\nTotal: " + number);
        }

        //  MAYOR ACTIONS
        static void ViewAllEventsForMayor()
        {
            ShowScreen("ALL EVENTS");
            if (_events.Count == 0)
            {
                Console.WriteLine("No events yet.");
                return;
            }

            Table table = NewEventTable("mayor");
            for (int i = 0; i < _events.Count; i++)
                AddEventRow(table, _events.GetAt(i), "mayor");

            AnsiConsole.Write(table);
        }

        // horizontal bar charts: one summary of all barangays, or one chart for a chosen barangay
        static void ViewAttendanceChart()
        {
            ShowScreen("ATTENDANCE CHART");
            string[] choices = { "All barangays (summary)", "A specific barangay" };
            string choice = ChooseFromList(choices);
            if (choice == null)
                return;

            if (choice == "All barangays (summary)")
            {
                ShowSummaryChart();
            }
            else
            {
                ShowScreen("ATTENDANCE CHART");
                Console.WriteLine("Barangays:");
                string name = ChooseFromList(Barangay.Names);
                if (name == null)
                    return;
                ShowBarangayChart(name);
            }
        }

        // one bar per barangay: registered citizens of that barangay in upcoming public events
        static void ShowSummaryChart()
        {
            ShowScreen("ATTENDANCE: ALL BARANGAYS");

            BarChart chart = new BarChart();
            chart.Width = 70;
            chart.Label = "Registered citizens per barangay (upcoming public events)";

            int total = 0;
            for (int b = 0; b < Barangay.Names.Length; b++)
            {
                int count = 0;
                for (int i = 0; i < _events.Count; i++)
                {
                    Event ev = _events.GetAt(i);
                    if (ev.IsPublic() && !ev.HasStarted())
                        count += CountRegisteredFrom(ev.Id, Barangay.Names[b]);
                }
                chart.AddItem(Markup.Escape(Barangay.Names[b]), count, Color.Green);
                total += count;
            }

            if (total == 0)
            {
                Console.WriteLine("No citizen has registered for an upcoming event yet.");
                return;
            }

            AnsiConsole.Write(chart);
            Console.WriteLine("\nTotal registered citizens: " + total);
        }

        // one bar per upcoming public event that this barangay can see (its own events and LGU events),
        // counting only the citizens of this barangay
        static void ShowBarangayChart(string barangayName)
        {
            ShowScreen("ATTENDANCE: " + barangayName.ToUpper());

            BarChart chart = new BarChart();
            chart.Width = 70;
            chart.Label = "Registered citizens of " + barangayName + " (upcoming public events)";

            int total = 0;
            bool any = false;

            for (int i = 0; i < _events.Count; i++)
            {
                Event ev = _events.GetAt(i);
                if (ev.IsPublic() && !ev.HasStarted() && EventVisibleTo(ev, barangayName))
                {
                    int registered = CountRegisteredFrom(ev.Id, barangayName);
                    chart.AddItem(Markup.Escape("ID " + ev.Id + " " + ev.Title), registered, Color.Green);
                    total += registered;
                    any = true;
                }
            }

            if (!any)
            {
                Console.WriteLine("No upcoming public events for " + barangayName + ".");
                return;
            }
            if (total == 0)
            {
                Console.WriteLine("No citizen of " + barangayName + " has registered yet.");
                return;
            }

            AnsiConsole.Write(chart);
            Console.WriteLine("\nTotal registered citizens: " + total);
        }

        //  CITIZEN ACTIONS
        // upcoming public events only, no organizer details
        static void ViewAllEventsForCitizen(User user)
        {
            ShowScreen("UPCOMING EVENTS");
            ShowUpcomingEventsTable(user);
        }

        // only events of the citizen's own barangay and LGU events
        static bool ShowUpcomingEventsTable(User user)
        {
            Table table = NewEventTable("citizen");
            bool any = false;

            for (int i = 0; i < _events.Count; i++)
            {
                Event ev = _events.GetAt(i);
                if (ev.IsPublic() && !ev.HasStarted() && EventVisibleTo(ev, user.GetBarangayName()))
                {
                    AddEventRow(table, ev, "citizen");
                    any = true;
                }
            }

            if (any)
                AnsiConsole.Write(table);
            else
                Console.WriteLine("No upcoming events.");

            return any;
        }

        static void RegisterForEvent(User user)
        {
            ShowScreen("REGISTER FOR AN EVENT");
            if (!ShowUpcomingEventsTable(user))
                return;

            Console.Write("\nEvent ID: ");
            int id = int.Parse(Console.ReadLine());

            Event ev = _events.FindById(id);
            if (ev == null || !ev.IsPublic() || !EventVisibleTo(ev, user.GetBarangayName()))
            {
                Console.WriteLine("No event found with ID " + id + ".");
                return;
            }
            if (ev.HasStarted())
            {
                Console.WriteLine("This event has already started.");
                return;
            }

            // the system checks the citizen's own profile against the event's rule
            Resident resident = FindResident(user);
            if (resident == null)
            {
                Console.WriteLine("Your resident record was not found.");
                return;
            }
            if (!ev.Rule.IsEligible(resident))
            {
                Console.WriteLine("\nCannot register. " + ev.Rule.GetReason());
                return;
            }

            _scheduler.Register(ev, user.Username);       // Windows task first
            string error = _participants.Add(id, user.Username, "Registered");

            if (error == null)
                Console.WriteLine("\nYou are registered for " + ev.Title + ".\nReminder scheduled in Windows Task Scheduler.");
            else
                Console.WriteLine("\nError: " + error);
        }

        static void ViewRegisteredEvents(string username)
        {
            Table table = new Table();
            table.Border = TableBorder.Square;
            table.AddColumn("ID");
            table.AddColumn("Event");
            table.AddColumn("Date");
            table.AddColumn("Venue");

            bool any = false;

            for (int i = 0; i < _participants.Count; i++)
            {
                Participation p = _participants.GetAt(i);
                if (p.Username == username && p.Status == "Registered")
                {
                    Event ev = _events.FindById(p.EventId);
                    AddRow(table, ev.Id.ToString(), ev.Title, ev.StartTime.ToString("MMM dd, yyyy"), ev.Venue);
                    any = true;
                }
            }

            Console.WriteLine(username + " is registered for:");
            if (any)
                AnsiConsole.Write(table);
            else
                Console.WriteLine("No registered events.");
        }

        // available to every role
        static void SearchCitizen()
        {
            ShowScreen("SEARCH A CITIZEN");
            Console.Write("Username: ");
            User found = _users.Find(Console.ReadLine());

            if (found == null || found.GetRole() != "Citizen")
            {
                Console.WriteLine("\nNo citizen found.");
                return;
            }

            Console.WriteLine();
            ViewRegisteredEvents(found.Username);
        }

        //  INVITATIONS (Barangay Official, LGU Representative, Mayor)
        static void RespondToInvitations(User user)
        {
            ShowScreen("INVITATIONS");

            Table table = new Table();
            table.Border = TableBorder.Square;
            table.AddColumn("ID");
            table.AddColumn("Event");
            table.AddColumn("From");
            table.AddColumn("Date");

            int pending = 0;

            for (int i = 0; i < _participants.Count; i++)
            {
                Participation p = _participants.GetAt(i);
                if (p.Username == user.Username && p.Status == "Pending")
                {
                    Event invited = _events.FindById(p.EventId);
                    AddRow(table, invited.Id.ToString(), invited.Title, OrganizerLabel(invited),
                           Event.FormatDateTime(invited.StartTime));
                    pending++;
                }
            }

            if (pending == 0)
            {
                Console.WriteLine("No pending invitations.");
                return;
            }

            AnsiConsole.Write(table);

            Console.Write("\nEvent ID to respond to: ");
            int id = int.Parse(Console.ReadLine());

            Participation chosen = _participants.Find(id, user.Username);
            if (chosen == null || chosen.Status != "Pending")
            {
                Console.WriteLine("Invalid event ID.");
                return;
            }

            Event ev = _events.FindById(id);
            ShowScreen("RESPOND TO: " + ev.Title + " (ID " + ev.Id + ")");
            string[] answers = { "Accept", "Decline" };
            string answer = ChooseFromList(answers);

            if (answer == "Accept")
            {
                if (ev.HasStarted())
                {
                    Console.WriteLine("This event has already started. The invitation was removed.");
                    _participants.Remove(id, user.Username);
                    return;
                }

                _scheduler.Register(ev, user.Username);   // Windows task first
                _participants.SetStatus(chosen, "Accepted");
                Console.WriteLine("\nAccepted. Reminder scheduled in Windows Task Scheduler.");
            }
            else if (answer == "Decline")
            {
                _participants.Remove(id, user.Username);
                Console.WriteLine("\nDeclined. The invitation was removed.");
            }
        }

        // prints a table of the events this user accepted (no screen clear, so other screens can reuse it)
        static void ViewAcceptedInvites(User user)
        {
            Table table = NewEventTable("invited");
            bool any = false;

            for (int i = 0; i < _participants.Count; i++)
            {
                Participation p = _participants.GetAt(i);
                if (p.Username == user.Username && p.Status == "Accepted")
                {
                    AddEventRow(table, _events.FindById(p.EventId), "invited");
                    any = true;
                }
            }

            if (any)
                AnsiConsole.Write(table);
            else
                Console.WriteLine("None.");
        }

        static bool ListOwnEvents(User user)
        {
            Console.WriteLine("Your events:");

            Table table = new Table();
            table.Border = TableBorder.Square;
            table.AddColumn("ID");
            table.AddColumn("Title");
            table.AddColumn("Date");
            table.AddColumn("Venue");

            bool any = false;

            for (int i = 0; i < _events.Count; i++)
            {
                Event ev = _events.GetAt(i);
                if (ev.OwnerUsername == user.Username)
                {
                    AddRow(table, ev.Id.ToString(), ev.Title, ev.StartTime.ToString("MMM dd, yyyy"), ev.Venue);
                    any = true;
                }
            }

            if (any)
                AnsiConsole.Write(table);
            else
                Console.WriteLine("You have no events yet.");

            return any;
        }

        // barangay official: list of the residents of his or her own barangay
        static void ViewBarangayResidents(User user)
        {
            string name = user.GetBarangayName();
            ShowScreen(name.ToUpper() + " RESIDENTS");

            Barangay barangay = FindBarangay(name);

            Table table = new Table();
            table.Border = TableBorder.Square;
            table.AddColumn("#");
            table.AddColumn("Name");
            table.AddColumn("Age");
            table.AddColumn("Sex");
            table.AddColumn("Purok");
            table.AddColumn("Household");
            table.AddColumn("Sector");

            for (int i = 0; i < barangay.Residents.Count; i++)
            {
                Resident r = barangay.Residents.GetAt(i);
                AddRow(table, (i + 1).ToString(), r.FullName, r.Age.ToString(), r.Sex,
                       r.Purok, r.HouseholdRole, r.GetSectors());
            }

            if (barangay.Residents.Count == 0)
                Console.WriteLine("No residents yet.");
            else
                AnsiConsole.Write(table);

            Console.WriteLine("\nTotal residents: " + barangay.Residents.Count);
        }

        // a citizen sees his or her own profile only
        static void ViewMyProfile(User user)
        {
            ShowScreen("MY PROFILE");

            Resident r = FindResident(user);
            if (r == null)
            {
                Console.WriteLine("Your resident record was not found.");
                return;
            }

            Table table = new Table();
            table.Border = TableBorder.Square;
            table.AddColumn("Field");
            table.AddColumn("Value");

            AddRow(table, "Username", r.Username);
            AddRow(table, "Barangay", user.GetBarangayName());
            AddRow(table, "Full name", r.FullName);
            AddRow(table, "Age", r.Age.ToString());
            AddRow(table, "Sex", r.Sex);
            AddRow(table, "Civil status", r.CivilStatus);
            AddRow(table, "Household role", r.HouseholdRole);
            AddRow(table, "Purok", r.Purok);
            AddRow(table, "Address", r.Address);
            AddRow(table, "PWD", Resident.YesNo(r.IsPwd));
            AddRow(table, "Solo parent", Resident.YesNo(r.IsSoloParent));
            AddRow(table, "Sector", r.GetSectors());

            AnsiConsole.Write(table);
        }

        // asks the personal details of a citizen; returns null if a choice was invalid
        static Resident ReadResident(string barangay)
        {
            string[] yesNo = { "Yes", "No" };

            // starts over if the citizen answers "Start over" on the confirmation screen
            while (true)
            {
                Resident r = new Resident();
                string details = "Barangay     : " + barangay + "\n";

                ShowSignUpScreen(details);
                r.FullName = ReadField("Full name: ");
                details += "Full name    : " + r.FullName + "\n";

                // a wrong age asks again, so the details already typed are not lost
                bool ageOk = false;
                while (!ageOk)
                {
                    ShowSignUpScreen(details);
                    Console.Write("Age: ");
                    try
                    {
                        r.Age = int.Parse(Console.ReadLine());
                        ageOk = true;
                    }
                    catch (FormatException)
                    {
                        Console.WriteLine("Please type a number.");
                        Pause();
                    }
                    catch (ArgumentException ex)
                    {
                        Console.WriteLine(ex.Message);
                        Pause();
                    }
                }
                details += "Age          : " + r.Age + "\n";

                string[] sexes = { "Male", "Female" };
                r.Sex = AskChoice("SIGN UP: Citizen", details, "Sex:", sexes);
                details += "Sex          : " + r.Sex + "\n";

                string[] statuses = { "Single", "Married", "Widowed", "Separated" };
                r.CivilStatus = AskChoice("SIGN UP: Citizen", details, "Civil status:", statuses);
                details += "Civil status : " + r.CivilStatus + "\n";

                string[] roles = { "Head", "Spouse", "Child", "Other relative" };
                r.HouseholdRole = AskChoice("SIGN UP: Citizen", details, "Role in household:", roles);
                details += "Household    : " + r.HouseholdRole + "\n";

                r.Purok = AskChoice("SIGN UP: Citizen", details, "Purok:", Barangay.Puroks);
                details += "Purok        : " + r.Purok + "\n";

                ShowSignUpScreen(details);
                r.Address = ReadField("Street / house address: ");
                details += "Address      : " + r.Address + "\n";

                string answer = AskChoice("SIGN UP: Citizen", details, "Person with disability (PWD)?", yesNo);
                r.IsPwd = (answer == "Yes");
                details += "PWD          : " + answer + "\n";

                answer = AskChoice("SIGN UP: Citizen", details, "Solo parent?", yesNo);
                r.IsSoloParent = (answer == "Yes");
                details += "Solo parent  : " + answer + "\n";

                // confirmation screen (the sector is computed from the age and the yes/no answers)
                string[] confirm = { "Yes, continue", "Start over" };
                string choice = AskChoice("SIGN UP: Citizen", details + "Sector       : " + r.GetSectors() + "\n",
                                          "Confirm your details?", confirm);
                if (choice == "Yes, continue")
                    return r;
            }
        }

        // shows a numbered list on a clean screen and asks again until the choice is valid
        // (a wrong number or a letter shows a message, then the same question is repeated)
        static string AskChoice(string title, string details, string question, string[] items)
        {
            while (true)
            {
                ShowScreen(title);
                if (details != "")
                {
                    Console.Write(details);
                    Console.WriteLine(new string('-', 50));
                }
                Console.WriteLine(question);

                try
                {
                    string choice = ChooseFromList(items);      // prints "Invalid choice." if out of range
                    if (choice != null)
                        return choice;
                }
                catch (FormatException)
                {
                    Console.WriteLine("Please type a number.");
                }
                Pause();
            }
        }

        // clears the screen and shows the details typed so far
        static void ShowSignUpScreen(string details)
        {
            ShowScreen("SIGN UP: Citizen");
            Console.Write(details);
            Console.WriteLine(new string('-', 50));
        }

        // typed characters are shown as *
        static string ReadPassword(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string password = "";

                ConsoleKeyInfo key = Console.ReadKey(true);
                while (key.Key != ConsoleKey.Enter)
                {
                    if (key.Key == ConsoleKey.Backspace)
                    {
                        if (password.Length > 0)
                        {
                            password = password.Substring(0, password.Length - 1);
                            Console.Write("\b \b");
                        }
                    }
                    else if (key.KeyChar >= ' ')
                    {
                        password += key.KeyChar;
                        Console.Write("*");
                    }
                    key = Console.ReadKey(true);
                }
                Console.WriteLine();

                if (password.Trim() != "")
                    return password;

                Console.WriteLine("Password cannot be blank.");
            }
        }

        // asks who may register; Enter keeps the suggested rule
        static Eligibility ChooseEligibility(Eligibility suggested)
        {
            Console.WriteLine("Eligibility (suggested: " + suggested.GetDescription() + "):");
            string[] options = { "All residents", "Senior Citizens (60 and above)", "Youth (15 to 30)",
                                 "Children (under 15)", "Women", "PWD", "Solo Parents",
                                 "Residents of a specific purok" };
            string[] codes = { "ALL", "SENIOR", "YOUTH", "CHILD", "WOMEN", "PWD", "SOLO", "PUROK" };

            for (int i = 0; i < options.Length; i++)
                Console.WriteLine((i + 1) + ". " + options[i]);

            Console.Write("Choose (press Enter for the suggested one): ");
            string input = Console.ReadLine().Trim();
            if (input == "")
                return suggested;

            int number = int.Parse(input);
            if (number < 1 || number > codes.Length)
            {
                Console.WriteLine("Invalid choice.");
                return null;
            }

            if (codes[number - 1] == "PUROK")
            {
                Console.WriteLine("\nPurok:");
                string purok = ChooseFromList(Barangay.Puroks);
                if (purok == null)
                    return null;
                return new PurokOnly(purok);
            }

            return Eligibility.FromCode(codes[number - 1]);
        }

        // default rule of each Community Program (the official may change it)
        static Eligibility SuggestedRule(string program)
        {
            if (program == "Feeding Program" || program == "Vaccination / Health Drive")
                return new Children();
            return new AllResidents();
        }

        static Barangay FindBarangay(string name)
        {
            for (int i = 0; i < _barangays.Length; i++)
            {
                if (_barangays[i].Name == name)
                    return _barangays[i];
            }
            return null;
        }

        // the profile of a citizen, from the resident file of his or her barangay
        static Resident FindResident(User citizen)
        {
            if (citizen == null)
                return null;

            Barangay barangay = FindBarangay(citizen.GetBarangayName());
            if (barangay == null)
                return null;

            return barangay.Residents.Find(citizen.Username);
        }

        // a barangay sees its own events and every LGU event
        static bool EventVisibleTo(Event ev, string barangayName)
        {
            User owner = _users.Find(ev.OwnerUsername);
            if (owner == null)
                return false;

            if (owner.GetRole() == "LGU Representative")
                return true;

            return owner.GetBarangayName() == barangayName;
        }

        // registered citizens of one barangay in one event
        static int CountRegisteredFrom(int eventId, string barangayName)
        {
            int total = 0;
            for (int i = 0; i < _participants.Count; i++)
            {
                Participation p = _participants.GetAt(i);
                if (p.EventId == eventId && p.Status == "Registered")
                {
                    User citizen = _users.Find(p.Username);
                    if (citizen != null && citizen.GetBarangayName() == barangayName)
                        total++;
                }
            }
            return total;
        }

        static string OrganizerLabel(Event ev)
        {
            User owner = _users.Find(ev.OwnerUsername);
            return owner.GetOrganizerName() + " (" + owner.Username + ")";
        }

        // who was invited to the event, with their answer
        static string InvitedList(int eventId)
        {
            string list = "";

            for (int i = 0; i < _participants.Count; i++)
            {
                Participation p = _participants.GetAt(i);
                if (p.EventId == eventId && p.Status != "Registered")
                {
                    if (list != "")
                        list += ", ";
                    list += _users.Find(p.Username).GetOrganizerName() + " (" + p.Status + ")";
                }
            }

            if (list == "")
                return "None";
            return list;
        }

        // asks until the text is not blank and has no '|' (the file separator)
        static string ReadField(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string text = Console.ReadLine().Trim();

                if (text != "" && !text.Contains("|"))
                    return text;

                Console.WriteLine("Invalid input. It cannot be blank or contain the '|' character.");
            }
        }

        // prints a numbered list and returns the chosen item, or null if the number is invalid
        static string ChooseFromList(string[] items)
        {
            for (int i = 0; i < items.Length; i++)
                Console.WriteLine((i + 1) + ". " + items[i]);

            Console.Write("Choose: ");
            int number = int.Parse(Console.ReadLine());

            if (number < 1 || number > items.Length)
            {
                Console.WriteLine("Invalid choice.");
                return null;
            }
            return items[number - 1];
        }

        // date, hour (1-12), minute, and AM/PM are asked separately,
        // then converted to 24-hour time in our own code
        static DateTime ReadDateTime(string label)
        {
            Console.Write(label + " date (yyyy-MM-dd): ");
            DateTime date = DateTime.ParseExact(Console.ReadLine(), "yyyy-MM-dd", null);

            Console.Write(label + " hour (1-12): ");
            int hour = int.Parse(Console.ReadLine());
            Console.Write(label + " minute (0-59): ");
            int minute = int.Parse(Console.ReadLine());
            Console.Write("AM or PM: ");
            string ampm = Console.ReadLine().Trim().ToUpper();

            if (hour < 1 || hour > 12 || minute < 0 || minute > 59 || (ampm != "AM" && ampm != "PM"))
                throw new ArgumentException("Invalid time. Use hour 1-12, minute 0-59, and AM or PM.");

            int hour24 = hour;
            if (ampm == "PM" && hour != 12)
                hour24 = hour + 12;
            if (ampm == "AM" && hour == 12)
                hour24 = 0;

            DateTime result = new DateTime(date.Year, date.Month, date.Day, hour24, minute, 0);
            Console.WriteLine(label + ": " + Event.FormatDateTime(result) + "\n");
            return result;
        }
    }
}