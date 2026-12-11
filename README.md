# SAYUD
A C# console-based Events Management & Monitoring System for a barangay and its LGU, using text file handling for data persistence and Windows Task Scheduler for automated reminders.

# SAYUD: Events Management & Monitoring System

## Project Overview
SAYUD is a console-based application developed using C#. It helps barangay officials and LGU staff schedule events without double-booking venues, helps citizens find and register for events meant for them, and helps the Mayor monitor activities and attendance.

The application uses text files for data storage and persistence, allowing information to be retained even after the program is closed. It also uses the Windows Task Scheduler to open a reminder automatically when an event starts, even if the program was closed.

## Features

- **User Authentication** – Sign up and log in as a Barangay Official, LGU Representative, Mayor, or Citizen, with SHA-256 password hashing.
- **Event Management** – Add, view, edit (date and time), and delete events from fixed barangay and LGU event catalogs.
- **Venue Conflict Checker** – Rejects two events using the same venue at overlapping times.
- **Citizen Profiles** – Citizens choose one of five barangays and are listed in that barangay's resident file.
- **Eligibility Rules** – Limit events to all residents, senior citizens, youth, children, women, PWD, solo parents, or a specific purok.
- **Invitations and Registrations** – Officials, the LGU, and the Mayor exchange invitations; citizens register for events of their own barangay and LGU events.
- **Automated Reminders** – Windows Task Scheduler launches the program at the event time and shows a reminder with a beep.
- **Mayor Monitoring** – View all events with details and attendance bar charts per barangay.
- **Search a Citizen** – View the events a citizen has joined.

## Technologies Used

- C#
- .NET 10
- System.IO (StreamWriter and StreamReader)
- System.Security.Cryptography (SHA-256)
- TaskScheduler (NuGet)
- Spectre.Console (NuGet)

## Requirements

- Windows 10 or 11 (required by the Windows Task Scheduler)
- .NET 10 
- Visual Studio or another compatible C# development environment

## Installation and Running

1. Download or clone this repository.
2. Open the solution or project file using Visual Studio.
3. Make sure the .NET 6 SDK or later is installed, then let Visual Studio restore the NuGet packages.
4. Build the project.
5. Run the built `.exe` in the output folder (`bin\Debug`) in a normal console window.

Do not move the `.exe` after events are scheduled, because each Windows task stores its path.

## Data Storage

The application stores its data in text files:

| File | Purpose |
|---|---|
| `users.txt` | Stores user accounts and password hashes |
| `<Name>_residents.txt` | Stores the resident list of each barangay (for example `Lahug_residents.txt`) |
| `events.txt` | Stores all events |
| `participation.txt` | Stores invitations and registrations |

These files allow the application to save and retrieve data between program executions.

## Project Structure

The project is organized into separate classes based on their responsibilities, including events and their types, user roles, eligibility rules, file managers, the Windows scheduler, the venue checker, and the user interface.

This modular structure helps improve code readability, organization, and maintainability.

## Limitations

- The application uses a console-based interface and runs on Windows only.
- Data is stored locally using text files instead of a database.
- Reminders appear only if the user is logged in to Windows on that computer.
- Passwords are hashed without a salt.
- Resident files store personal data in plain text and should be kept on a protected computer.
- The attendance chart counts registered citizens, not actual attendance.
- Only the date and time of an event can be edited after it is created.

## Developer
Developed as a student programming project to demonstrate object-oriented programming, file handling, data persistence, validation, and basic application development using C#.
