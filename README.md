# Azunt.NoteManagement

Note management module for the Azunt project using Blazor and EF Core.

Azunt 프로젝트의 Note 관리 모듈입니다.

- Entity Framework Core 기반 CRUD
- Dapper, ADO.NET 대체 구현 포함
- Blazor Server 컴포넌트 예제 제공

## Version 1.1.0

기본 테이블은 `dbo.Notes`이며, 기존 게시판과 충돌할 경우 별도의 테이블을 설정합니다.

```json
{
  "Azunt": {
    "NoteManagement": {
      "TableName": "BlazorNotes",
      "EnableSeeding": false,
      "FailOnSchemaError": false
    }
  }
}
```

- `TableName`: dbo 스키마 내 단일 SQL 식별자(ASCII 영문/숫자/밑줄, 1~128자, 숫자로 시작 불가). 기본값 `Notes`. 초기화 및 세 Repository 모두 동일한 설정 사용. 변경 후 앱 재시작 필요.
- `EnableSeeding`: 기본값 `false`. `true`인 경우 빈 테이블에 샘플 노트 2개 삽입. 기존 자동 시딩 동작이 변경됩니다. 데모 프로젝트는 명시적으로 `true` 설정.
- `FailOnSchemaError`: 기본값 `false`(오류 로깅 후 계속). `true`는 초기화 예외를 호출자에게 전달합니다. 호출자가 예외를 처리하면 호스트가 계속 실행될 수 있습니다.
- 기존 테이블의 매핑 컬럼 타입, 길이, NULL 여부, BIGINT IDENTITY 단일 PK 및 매핑되지 않은 필수 컬럼을 검증합니다. 누락된 컬럼과 기본값은 보강하되, 기존 컬럼의 타입 변경/삭제/데이터 복사/이름 변경을 하지 않습니다. 1.0.x의 NTEXT Content 및 NVARCHAR(512) Title은 허용합니다. 기존 필수 컬럼이 nullable이면 수동 마이그레이션 검토가 필요합니다.
- 테이블 단위 트랜잭션 및 `sp_getapplock`을 사용합니다. 초기화 계정에 SQL Server DDL 및 해당 프로시저 실행 권한이 필요합니다.
- `NoteTableEnhancer`는 동일한 스키마 초기화 경로를 사용하며 샘플 데이터는 생성하지 않습니다.
- SQL 프로젝트는 기본 `dbo.Notes` 스키마를 정의합니다. 사용자 지정 이름은 런타임 초기화로 생성됩니다. SSDT 게시 시 기존 DB에 대한 자동 스키마 변경을 검토하십시오.

### DI 등록 (기존 호출 유지)

```csharp
builder.Services.AddDependencyInjectionContainerForNoteApp(connectionString,
    Azunt.Models.Enums.RepositoryMode.EfCore);
// Dapper 또는 AdoNet도 동일한 appsettings 설정을 사용합니다.
// 기존 별도 NoteDbContextFactory 등록은 불필요합니다.
```

```csharp
NotesTableBuilder.Run(app.Services, forMaster: true);
// forMaster: false는 DefaultConnection의 dbo.Tenants 연결 문자열 목록을 사용합니다.
```

직접 생성 시 기존 생성자는 `Notes`를 사용합니다. 사용자 지정 이름은 `NoteManagementOptions`를 받는 새 생성자로 전달합니다. DI에서 옵션을 재정의할 경우 초기화와 Repository에 동일한 인스턴스 설정을 전달하십시오.

### Hawaso 적용

`src/Hawaso/Hawaso.csproj`의 Azunt.NoteManagement 패키지 버전을 1.1.0으로 변경하고 위 `Azunt:NoteManagement` 설정을 기존 `appsettings.json`에 병합합니다. 기존 `dbo.Notes`는 DotNetNote용으로 유지합니다. 이전 Azunt 버전에서 추가했던 컬럼은 자동 삭제하지 않습니다. 기존 Azunt 데이터가 있다면 백업 및 수동 이전 검토가 필요합니다. Employees 초기화 오류는 별도 패키지 문제입니다.

### Build / Pack / Smoke test

Repository root에서:

```powershell
dotnet build ./src/Azunt.NoteManagement/Azunt.NoteManagement/Azunt.NoteManagement.csproj -c Release
dotnet pack ./src/Azunt.NoteManagement/Azunt.NoteManagement/Azunt.NoteManagement.csproj -c Release --no-build -o ./artifacts
dotnet run --project ./tests/Azunt.NoteManagement.SmokeTests
```

SQL 통합 테스트는 전용 테스트 DB에서만 실행하세요. 환경 변수 `AZUNT_NOTE_TEST_CONNECTION`에 연결 문자열을 지정하면 별도 임시 테이블을 생성하여 세 Repository 및 레거시 스키마 거부를 검사하고 정리합니다. 운영 DB를 사용하지 마십시오. 설정하지 않으면 EF 모델 매핑 및 이름 검증만 실행합니다.
