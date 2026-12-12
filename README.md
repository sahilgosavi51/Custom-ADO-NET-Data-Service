# Custom ADO.NET Data Service with Caching and Web API

## 📌 Project Overview

The **Custom ADO.NET Data Service** is an ASP.NET Core Web API project that provides a reusable data access layer using ADO.NET.

This project demonstrates how to perform database operations using connected and disconnected models, manage database transactions, create RESTful API endpoints, and implement caching to improve application performance.

## 🎯 Objectives

- Create a reusable data access layer using ADO.NET.
- Perform CRUD operations (Create, Read, Update, Delete).
- Use SqlConnection and SqlCommand for database operations.
- Retrieve disconnected data using SqlDataAdapter and DataSet.
- Implement database transaction handling.
- Develop RESTful Web API endpoints.
- Implement memory caching for better performance.
- Return API responses in JSON format.

## 🛠️ Technologies Used

| Technology | Purpose |
|---|---|
| C# | Programming Language |
| ASP.NET Core Web API | Backend Development |
| ADO.NET | Database Connectivity |
| SQL Server | Database Management |
| SqlConnection | Database Connection |
| SqlCommand | Execute SQL Queries |
| DataSet | Disconnected Data Management |
| IMemoryCache | Caching |
| JSON | API Data Format |
| Visual Studio / VS Code | Development Environment |

## ⚙️ Key Features

### 1. CRUD Operations
- Create new student records.
- Retrieve student information.
- Update existing student records.
- Delete student records.

### 2. Connected Architecture
Uses:
- SqlConnection
- SqlCommand
- SqlDataReader

### 3. Disconnected Architecture
Uses:
- SqlDataAdapter
- DataSet

### 4. Database Transactions
Supports transaction handling to maintain data consistency during multiple database operations.

### 5. RESTful Web API
Provides API endpoints to perform database operations and exchange data in JSON format.

### 6. Caching
Uses in-memory caching to temporarily store frequently accessed data and reduce unnecessary database calls.

## 📂 Project Structure

```text
Custom-ADO-NET-Data-Service/
│
├── AdoNetDataService/
│   │
│   ├── Controllers/
│   ├── Data/
│   ├── Models/
│   ├── appsettings.json
│   ├── Program.cs
│   └── AdoNetDataService.csproj
│
└── README.md
```

*Note: Folder structure may vary depending on the implementation.*

## 🚀 How to Run the Project

**Step 1: Clone the Repository**

```bash
git clone https://github.com/sahilgosavi51/Custom-ADO-NET-Data-Service.git
```

**Step 2: Open the Project**

```bash
cd Custom-ADO-NET-Data-Service
```

Open the `AdoNetDataService` project in Visual Studio or VS Code.

**Step 3: Configure SQL Server**

Update your database connection string in `appsettings.json`.

**Step 4: Create the Database**

Create your SQL Server database and the required tables.

**Step 5: Restore Dependencies**

```bash
dotnet restore
```

**Step 6: Run the Application**

```bash
dotnet run
```

**Step 7: Test the API**

Open the application URL in your browser or use Postman to test the available API endpoints.

## 📡 API Operations

The project supports the following REST API operations:

| HTTP Method | Operation |
|---|---|
| GET | Retrieve Student Records |
| POST | Add New Student |
| PUT | Update Student Details |
| DELETE | Delete Student Record |

*Use the actual routes defined in your controllers when testing.*

## 💡 Learning Outcomes

Through this project, I learned:

- Database connectivity using ADO.NET.
- Implementation of CRUD operations.
- Connected and disconnected database architecture.
- SQL Server integration with ASP.NET Core.
- RESTful API development.
- Database transaction management.
- Implementation of caching techniques.
- Working with JSON responses.

## 👨‍💻 Author

**Sahil Ravinder Gosavi**

B.Sc. Information Technology (B.Sc. IT)

GitHub: [@sahilgosavi51](https://github.com/sahilgosavi51)

## 🔗 Project Repository

[Custom ADO.NET Data Service – GitHub](https://github.com/sahilgosavi51/Custom-ADO-NET-Data-Service)

---

⭐ If you find this project useful, feel free to explore the repository!
