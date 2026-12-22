# Artemis Banking Pro (ABP)

Sistema bancario en .NET 9 con dos aplicaciones que comparten la misma base de datos:

- **Aplicación web** (`ArtemisBankingPro.WebApp`): para administradores, cajeros y clientes.
- **API** (`ArtemisBankingPro.WebApi`): para administradores y comercios. Incluye el procesador de pagos HermesPay.

## Contenido

- [Requisitos](#requisitos)
- [Instalación desde cero](#instalación-desde-cero)
- [Actualizar una copia existente](#actualizar-una-copia-existente)
- [Usuarios iniciales](#usuarios-iniciales)
- [Configurar el correo](#configurar-el-correo)
- [Tests](#tests)
- [Estructura](#estructura)
- [Problemas frecuentes](#problemas-frecuentes)
- [Pendientes](#pendientes)

## Requisitos

- Git
- SDK de .NET 9
- SQL Server (Developer o Express)
- La herramienta de migraciones de Entity Framework:

```powershell
dotnet tool install --global dotnet-ef
```

## Instalación desde cero

Todos los comandos se ejecutan en PowerShell, desde la carpeta de la solución.

### 1. Clonar el repositorio

```powershell
git clone https://github.com/29-Robert/Artemis-Banking-Pro-ABP.git
cd Artemis-Banking-Pro-ABP
```

### 2. Indicar el servidor de base de datos (solo si no es `localhost`)

El proyecto se conecta a `localhost` con la autenticación de Windows. Si usas SQL Server Express, el servidor
suele ser `localhost\SQLEXPRESS`. Guarda tu conexión en las dos aplicaciones, sin modificar los `appsettings`:

```powershell
$conexion = "Server=localhost\SQLEXPRESS;Database=ArtemisBankingProDB;Trusted_Connection=True;TrustServerCertificate=True;"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" $conexion --project ArtemisBankingPro.WebApp
dotnet user-secrets set "ConnectionStrings:DefaultConnection" $conexion --project ArtemisBankingPro.WebApi
```

### 3. Crear la base de datos

Descarga los paquetes y crea la base `ArtemisBankingProDB` con las tablas, los roles y los usuarios iniciales:

```powershell
dotnet restore
dotnet ef database update -p ArtemisBankingPro.Persistence -s ArtemisBankingPro.WebApp
```

### 4. Crear la clave JWT

La API firma sus tokens con una clave que no está en el repositorio, y no arranca sin ella. Este comando genera
una al azar y la guarda solo en tu computadora:

```powershell
dotnet user-secrets set "JwtSettings:Key" ([guid]::NewGuid().ToString("N") + [guid]::NewGuid().ToString("N")) --project ArtemisBankingPro.WebApi
```

Cada integrante puede tener una clave distinta. Si la pierdes, repite el comando: solo habrá que volver a iniciar
sesión en la API.

### 5. Ejecutar

Aplicación web, en <http://localhost:5093>:

```powershell
dotnet run --project ArtemisBankingPro.WebApp
```

API, en <http://localhost:5192/swagger>:

```powershell
dotnet run --project ArtemisBankingPro.WebApi
```

En Swagger, inicia sesión con `POST /account/login`, copia el valor de `jwt` y, en el botón **Authorize**,
escribe `Bearer ` seguido del token.

## Actualizar una copia existente

No hace falta volver a clonar. Guarda antes tus cambios en un commit.

1. Trae los cambios:

   ```powershell
   git pull
   ```

2. Aplica las migraciones nuevas. Tus datos se conservan, pero los usuarios iniciales pueden volver a su contraseña
   original si a tu base le faltaba alguna migración antigua:

   ```powershell
   dotnet restore
   dotnet ef database update -p ArtemisBankingPro.Persistence -s ArtemisBankingPro.WebApp
   ```

3. Si todavía no tienes clave JWT, créala como se indica en el [paso 4](#4-crear-la-clave-jwt). Solo se hace una vez.

> Después de actualizar no vuelvas a una versión anterior del código con la misma base: las contraseñas se guardan en
> un formato nuevo la primera vez que cada usuario inicia sesión, y las versiones anteriores no lo reconocen.

## Usuarios iniciales

La base de datos se crea con un usuario activo por cada rol:

| Usuario    | Rol           | Dónde inicia sesión   |
|------------|---------------|-----------------------|
| `admin`    | Administrador | Aplicación web y API  |
| `cajero`   | Cajero        | Aplicación web        |
| `cliente`  | Cliente       | Aplicación web        |
| `comercio` | Comercio      | API                   |

Todos comparten la contraseña de desarrollo indicada en
[ApplicationDbContext.cs](ArtemisBankingPro.Persistence/Contexts/ApplicationDbContext.cs), junto a los datos iniciales.
No uses estos usuarios fuera de un entorno de desarrollo.

Después de 5 intentos fallidos, la cuenta se bloquea durante 5 minutos.

## Configurar el correo

> Pendiente: todavía no se ha probado un envío real con la configuración actual.

Es opcional para arrancar, pero sin correo no llegan los enlaces de activación ni de restablecimiento. Por eso:

- los usuarios nuevos quedan inactivos;
- quien use "olvidé mi contraseña" queda con la cuenta inactiva hasta que un enlace le llegue. No lo pruebes con `admin`.

Para usar Gmail hace falta una **contraseña de aplicación**, que se crea en la cuenta de Google con la verificación en
dos pasos activada. La contraseña normal no funciona.

```powershell
dotnet user-secrets set "MailSettings:EmailFrom" "tu-correo@gmail.com" --project ArtemisBankingPro.WebApp
dotnet user-secrets set "MailSettings:SmtpUser" "tu-correo@gmail.com" --project ArtemisBankingPro.WebApp
dotnet user-secrets set "MailSettings:SmtpPass" "tu-contraseña-de-aplicación" --project ArtemisBankingPro.WebApp
```

La API también envía correos: repite los tres comandos con `--project ArtemisBankingPro.WebApi`.

**Nunca escribas claves ni contraseñas en los `appsettings`**, porque se subirían al repositorio.

## Tests

```powershell
dotnet test ArtemisBankingPro.Tests
```

Usan bases de datos en memoria: no necesitan SQL Server ni modifican la base local.

## Estructura

| Proyecto         | Contenido                                                            |
|------------------|----------------------------------------------------------------------|
| `Domain`         | Entidades, enumeraciones e interfaces de repositorios                |
| `Application`    | Casos de uso (comandos y consultas), validaciones y servicios        |
| `Persistence`    | Entity Framework, migraciones, repositorios y ASP.NET Identity       |
| `Infrastructure` | Correo y tokens JWT                                                  |
| `WebApp`         | Aplicación web MVC                                                   |
| `WebApi`         | API REST                                                             |
| `Tests`          | Tests unitarios y de integración                                     |

Si cambias una entidad, crea su migración e inclúyela en el mismo commit:

```powershell
dotnet ef migrations add NombreDelCambio -p ArtemisBankingPro.Persistence -s ArtemisBankingPro.WebApp
```

## Problemas frecuentes

| Problema | Solución |
|----------|----------|
| "Falta la clave JWT" al iniciar la API | [Crear la clave JWT](#4-crear-la-clave-jwt) |
| "Invalid column name" o "El nombre de columna no es válido" al iniciar sesión | Faltan migraciones: repite `dotnet ef database update` |
| No se puede conectar a SQL Server | Comprueba que el servicio esté iniciado y revisa el [paso 2](#2-indicar-el-servidor-de-base-de-datos-solo-si-no-es-localhost) |
| "No se encuentra el archivo de recursos project.assets.json" | Ejecuta `dotnet restore` |
| No se reconoce `dotnet-ef` | Instálalo como se indica en [Requisitos](#requisitos) y abre otra terminal |
| "Su cuenta está bloqueada temporalmente" | Espera 5 minutos |
| No llega el correo de activación | [Configurar el correo](#configurar-el-correo) |

## Pendientes

- [ ] Configurar una cuenta de Gmail y probar el envío real de los correos ([cómo hacerlo](#configurar-el-correo)).
- [x] Recorrer en la aplicación web las partes que hasta ahora solo cubren los tests automáticos:
  - transferencias entre cuentas;
  - beneficiarios;
  - pagos de tarjetas y préstamos desde el cajero.
- [x] Revisar el aspecto de las pantallas con cada rol.
- [x] Corregir los fallos encontrados en ese recorrido.
- [x] Usar el servicio genérico (`IGenericService<T>`): lo utilizan las consultas de usuarios.

## Integrantes

Ver [Integrantes.txt](Integrantes.txt).
