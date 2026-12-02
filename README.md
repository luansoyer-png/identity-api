# Identity API

API REST de autenticação e autorização desenvolvida em **C# / ASP.NET Core 8**, demonstrando boas práticas de segurança de aplicações: **hash seguro de senhas (PBKDF2 via `PasswordHasher`)**, **autenticação JWT Bearer (HS256)**, **autorização baseada em papéis (RBAC — `Admin` e `User`)**, **Rate Limiting** em endpoints de autenticação e **proteção contra exposição de informações sensíveis**.

---

## 1. Problema que Resolve

Sistemas web modernos precisam autenticar usuários sem armazenar senhas em texto puro, controlar permissões de acesso por perfil (RBAC), impedir abusos por força bruta com Rate Limiting e evitar vazamento de informações sensíveis (como hashes, stack traces ou enumeração de contas).

---

## 2. Funcionalidades

- Cadastro de usuários (`POST /api/auth/register`) com validação de complexidade de senha e hash seguro **PBKDF2** (`IPasswordHasher<ApplicationUser>`).
- Login (`POST /api/auth/login`) com resposta genérica `Invalid email or password.` em falhas (mitiga enumeração de usuários).
- Emissão e validação de tokens **JWT** (`GET /api/auth/validate`).
- Controle de acesso por papéis (**RBAC**):
  - `GET /api/users/me` — qualquer usuário autenticado (`[Authorize]`).
  - `GET /api/admin/users` — restrito a `Admin` (`[Authorize(Roles = "Admin")]`).
  - `PATCH /api/admin/users/{id}/role` — promoção/alteração de papel restrita a `Admin`.
- **Rate Limiting** (`FixedWindowLimiter`) aplicado em `/api/auth/register` e `/api/auth/login` retornando `429 Too Many Requests`.
- Tratamento global seguro de erros (`application/problem+json`) sem exposição de detalhes internos.

---

## 3. Tecnologias Utilizadas

| Categoria | Tecnologia |
| :--- | :--- |
| Linguagem & Runtime | C# 12 / .NET 8 (LTS) |
| Framework & Segurança | ASP.NET Core Web API, `JwtBearer`, `PasswordHasher` (PBKDF2), `RateLimiting` |
| Persistência | PostgreSQL 16 + Entity Framework Core 8 (`Npgsql`) |
| Documentação | Swagger / OpenAPI com esquema Bearer JWT |
| Testes & CI | xUnit, `WebApplicationFactory`, SQLite in-memory, Docker, GitHub Actions |

---

## 4. Arquitetura e Fluxo de Autenticação

```mermaid
flowchart LR
    Client["Cliente HTTP"] --> RL["Rate Limiter (AuthRateLimit)"]
    RL --> Auth["JwtBearer Authentication"]
    Auth --> RBAC["Authorization (RBAC: Admin / User)"]
    RBAC --> Ctrl["Controllers (Auth, Users, Admin)"]
    Ctrl --> Svc["AuthService (PBKDF2 + JWT)"]
    Svc --> PG[("PostgreSQL (users)")]
```

---

## 5. Estrutura de Diretórios

```text
04-identity-api/
├── .config/dotnet-tools.json
├── .github/workflows/ci.yml
├── src/Identity.Api/
│   ├── Controllers/          # AuthController, UsersController, AdminController
│   ├── Data/                 # IdentityDbContext e Migrations EF Core
│   ├── Domain/               # ApplicationUser e AppRoles (Admin, User)
│   ├── DTOs/                 # RegisterRequest, LoginRequest, AuthTokenResponse, UserProfileResponse
│   ├── Exceptions/           # SecurityApiException, UnauthorizedCredentialsException, Conflict, NotFound
│   ├── Middleware/           # GlobalExceptionMiddleware
│   ├── Options/              # JwtOptions, RateLimitingOptions
│   ├── Security/             # JwtTokenService
│   ├── Services/             # AuthService
│   ├── Program.cs
│   └── appsettings.json
├── tests/
│   ├── Identity.UnitTests/
│   └── Identity.IntegrationTests/
├── .env.example
├── Dockerfile
├── docker-compose.yml
├── LICENSE
└── Identity.sln
```

---

## 6. Pré-requisitos, Instalação e Configuração

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- PostgreSQL 16+ ou Docker Compose

```bash
git clone https://github.com/luansoyer-png/identity-api.git
cd identity-api
cp .env.example .env
dotnet restore Identity.sln
```

Defina `Jwt__SigningKey` (mínimo 32 bytes aleatórios) e `ConnectionStrings__DefaultConnection` no `.env`.

---

## 7. Como Executar

```bash
# Via .NET CLI
dotnet tool restore
dotnet tool run dotnet-ef database update --project src/Identity.Api
dotnet run --project src/Identity.Api

# Ou via Docker Compose
docker compose up --build
```

Swagger disponível em `http://localhost:8083/swagger`.

---

## 8. Como Executar os Testes

```bash
dotnet test Identity.sln --configuration Release --verbosity normal
```

### Evidências de Testes Executados

| Suíte | Projeto | Testes Executados | Aprovados |
| :--- | :--- | :---: | :---: |
| Testes Unitários | `Identity.UnitTests` | 2 | 2 |
| Testes de Integração | `Identity.IntegrationTests` | 3 | 3 |
| **Total** | **Identity.sln** | **5** | **5** |

---

## 9. Exemplos de Endpoints

```bash
# Registrar usuário
curl -X POST http://localhost:8083/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"fullName":"Luan Matos","email":"luan@example.com","password":"StrongPassword123"}'

# Login (retorna JWT Bearer)
curl -X POST http://localhost:8083/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"luan@example.com","password":"StrongPassword123"}'

# Consultar perfil autenticado
curl http://localhost:8083/api/users/me \
  -H "Authorization: Bearer SEU_TOKEN_JWT"

# Rota administrativa (requer Role = Admin; retorna 403 para Role = User)
curl http://localhost:8083/api/admin/users \
  -H "Authorization: Bearer TOKEN_ADMIN"
```

---

## 10. Decisões Técnicas, Limitações e Melhorias Futuras

- **Decisões:** `ClockSkew = TimeSpan.Zero` para expiração exata de tokens; DTOs nunca expõem `PasswordHash`; `PasswordHasher<ApplicationUser>` suporta rehash automático em evoluções criptográficas.
- **Limitações:** ainda não possui Refresh Token com rotação e revogação (blacklist).
- **Melhorias futuras:** implementar Refresh Tokens persistidos com rotação, MFA (TOTP), chaves assimétricas (RS256/JWKS) e Rate Limiting distribuído com Redis.
