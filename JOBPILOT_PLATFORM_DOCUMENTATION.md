# JobPilot Platform — Architecture & Workflow Documentation

## 1. System Overview

**JobPilot** is a production-grade, AI-powered career platform designed to help users land jobs by acting as an intelligent career agent. It analyzes job descriptions, compares them against a candidate's existing profile, dynamically asks clarifying questions to fill in gaps, and automatically generates ATS-optimized, LaTeX-compiled PDF resumes. 

The application uses a **modular Microservices Architecture** built with **.NET 8 (C#)** for the backend, **Flutter** for the frontend, and **Google's Gemini 2.0 Flash** model integrated via the **Model Context Protocol (MCP)**.

---

## 2. Core Microservices Architecture

| Component | Technology | Description |
| :--- | :--- | :--- |
| **Flutter Frontend** | Dart / Flutter Web | The user interface featuring an anime-themed, premium design. Handles routing, chat interface, profile building, and PDF previews. |
| **API Gateway** | YARP (.NET 8) | Serves as the single entry point (`localhost:8080`). Handles routing requests to the appropriate microservices and translates JWT tokens into `X-User-Id` headers. |
| **Identity Service** | .NET 8 / PostgreSQL | Manages user registration, authentication, password hashing, and JWT issuance (with `sub` and email claims). |
| **Profile Service** | .NET 8 / PostgreSQL | The **Source of Truth** for a candidate's career data. Manages CRUD operations for personal details, experiences, education, and skills. |
| **Job Search Service** | .NET 8 | Handles fetching and parsing job descriptions from URLs or user input (using web scraping or Tavily integrations). |
| **AI Orchestrator** | .NET 8 / Redis | The "Brain" of the platform. Manages chat sessions, interfaces with Gemini 2.0, and executes the state machine for the career agent workflow. |
| **MCP Service** | .NET 8 | Exposes internal backend capabilities (like `get_candidate_profile`, `add_experience`) as standardized tools that the AI Orchestrator can trigger. |
| **Resume Service** | .NET 8 | Responsible for taking AI-generated JSON/text and orchestrating the creation of a tailored LaTeX document. Also manages ATS scoring logic. |
| **LaTeX Service** | Docker / `pdflatex` | A sandboxed container that accepts raw LaTeX code and compiles it safely into a binary PDF stream. |

---

## 3. The Core JobPilot Workflow

This is the primary user journey and how the backend systems interact to facilitate it:

### Phase 1: Identity & Setup
1. **Registration/Login**: User signs up. The `IdentityService` creates the user and issues a JWT.
2. **Profile Creation**: The user inputs their baseline career history (skills, previous roles). The `ProfileService` persists this securely in PostgreSQL.

### Phase 2: Job Analysis & AI Context
3. **Job Input**: The user pastes a job URL or description into the AI Chat.
4. **Context Retrieval**: Before answering, the `AiOrchestrator` uses the `McpService` to fetch the user's **current persisted profile**.
5. **Gap Analysis**: The AI Agent compares the Job Requirements against the user's Verified Profile. 

### Phase 3: Dynamic Questioning
6. **Targeted Questions**: The AI notices missing requirements (e.g., "The job needs Kubernetes, which isn't in your profile. Have you used it?").
7. **Profile Update**: If the user says yes, the AI calls an MCP tool to save that new experience to the `ProfileService`.

### Phase 4: Resume Generation & ATS
8. **Drafting**: Once all gaps are addressed, the AI drafts a tailored resume.
9. **LaTeX Compilation**: The `ResumeService` sends the draft to the `LaTeXService`, which compiles the PDF.
10. **ATS Scoring**: The resume is scored against the job description to provide a match percentage, which is displayed on the frontend.

---

## 4. Workflow Sequence Diagram

This Mermaid diagram illustrates the end-to-end data flow when a user asks the AI to analyze a job and create a resume.

```mermaid
sequenceDiagram
    autonumber
    actor User
    participant Frontend as Flutter App
    participant Gateway as API Gateway
    participant AI as AI Orchestrator
    participant Gemini as Gemini 2.0 API
    participant MCP as MCP Service
    participant Profile as Profile Service
    participant Resume as Resume Service
    participant Latex as LaTeX Service

    User->>Frontend: "I want to apply for this Job URL"
    Frontend->>Gateway: POST /api/v1/chat/message (JWT)
    Gateway->>AI: Forward Request + X-User-Id
    
    %% AI Context Gathering Phase
    AI->>MCP: Call Tool: get_candidate_profile(userId)
    MCP->>Profile: Fetch User Data (PostgreSQL)
    Profile-->>MCP: Candidate Profile Data
    MCP-->>AI: Formatted Profile Summary
    
    %% AI Thinking Phase
    AI->>Gemini: Prompt: "Analyze Job vs Profile"
    Gemini-->>AI: Gap Analysis & Questions ("Do you know AWS?")
    
    AI-->>Gateway: Chat Response
    Gateway-->>Frontend: "Do you know AWS?"
    Frontend-->>User: Display Message
    
    %% User Answers Question
    User->>Frontend: "Yes, I used AWS for 2 years"
    Frontend->>Gateway: POST /api/v1/chat/message (JWT)
    Gateway->>AI: Forward Request
    
    %% AI Updating Profile
    AI->>Gemini: "User used AWS for 2 years"
    Gemini-->>AI: Execute Tool: add_experience
    AI->>MCP: Call Tool: add_experience(userId, "AWS", "2 years")
    MCP->>Profile: Persist New Experience
    Profile-->>MCP: Success
    MCP-->>AI: Experience Added
    
    %% Resume Generation Phase
    AI->>Gemini: "Profile complete. Draft tailored Resume."
    Gemini-->>AI: Generated Resume Content
    
    AI->>Resume: POST /api/v1/resumes/generate
    Resume->>Latex: POST /compile (Raw LaTeX)
    Latex-->>Resume: Binary PDF Stream
    
    Resume->>Resume: Run ATS Analysis Algorithm
    Resume-->>AI: Resume ID, ATS Score (e.g., 92%)
    
    AI-->>Gateway: Final Chat Response & Resume Link
    Gateway-->>Frontend: Display Success & ATS Score
    Frontend-->>User: "Your PDF is ready! Score: 92%"
```

---

## 5. Security & Data Isolation
* **API Gateway JWT Transformation**: The frontend only sends standard JWTs. The Gateway validates the JWT, extracts the `sub` claim (Subject/User ID), and forwards it as a trusted `X-User-Id` header to downstream services.
* **Strict Multi-Tenant Isolation**: Services like `ProfileService` and `ResumeService` ALWAYS filter database queries by `CandidateProfileId` / `UserId` to ensure users can never access each other's data.
* **Sandbox Execution**: `pdflatex` runs in an isolated container because LaTeX can execute shell commands. This prevents malicious prompts from compromising the host server.
