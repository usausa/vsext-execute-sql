# Configuration examples

## Connections

### SQL Server

```json
{
  "connections": {
    "windows": {
      "provider": "sqlserver",
      "connectionString": "Server=localhost;Database=Sample;Integrated Security=true;Trust Server Certificate=true"
    },
    "login": {
      "provider": "sqlserver",
      "connectionString": "Server=localhost,1433;Database=Sample;User ID=app;Password=${env:SAMPLE_DB_PASSWORD};Trust Server Certificate=true"
    },
    "localdb": {
      "provider": "sqlserver",
      "connectionString": "Server=(localdb)\\MSSQLLocalDB;Database=Sample;Integrated Security=true"
    }
  }
}
```

`Trust Server Certificate=true` is for servers without a trusted certificate, such as those for development.

### PostgreSQL

```json
{
  "connections": {
    "dev": {
      "provider": "postgres",
      "connectionString": "Host=localhost;Port=5432;Database=sample;Username=app;Password=${env:SAMPLE_DB_PASSWORD}"
    },
    "readonly": {
      "provider": "postgres",
      "connectionString": "Host=localhost;Port=5432;Database=sample;Username=app;Password=${env:SAMPLE_DB_PASSWORD};Options=-c default_transaction_read_only=on"
    }
  }
}
```

### MySQL

```json
{
  "connections": {
    "dev": {
      "provider": "mysql",
      "connectionString": "Server=localhost;Port=3306;Database=sample;User ID=app;Password=${env:SAMPLE_DB_PASSWORD}"
    }
  }
}
```

### SQLite

Paths start from the folder of the configuration file.

```json
{
  "connections": {
    "local": {
      "provider": "sqlite",
      "connectionString": "Data Source=App/app.db"
    },
    "readonly": {
      "provider": "sqlite",
      "connectionString": "Data Source=App/app.db;Mode=ReadOnly"
    },
    "create": {
      "provider": "sqlite",
      "connectionString": "Data Source=App/new.db;Mode=ReadWriteCreate"
    }
  }
}
```

## Production

All SQL that can change data is confirmed before execution, in Visual Studio and on the command line.

```json
{
  "connections": {
    "dev": {
      "provider": "sqlserver",
      "connectionString": "Server=localhost;Database=Sample;Integrated Security=true;Trust Server Certificate=true"
    },
    "production": {
      "provider": "sqlserver",
      "connectionString": "Server=db.example.com;Database=Sample;Integrated Security=true",
      "confirm": "changes"
    }
  }
}
```

## Different databases in folders

Only the nearest folder is used. The files of the parent folders are not merged.

```
.execute-sql.json
Main/Query.sql
Log/.execute-sql.json
Log/Query.sql
```

`.execute-sql.json`:

```json
{
  "connections": {
    "main": {
      "provider": "sqlserver",
      "connectionString": "Server=localhost;Database=Main;Integrated Security=true;Trust Server Certificate=true"
    }
  }
}
```

`Log/.execute-sql.json`:

```json
{
  "connections": {
    "log": {
      "provider": "sqlite",
      "connectionString": "Data Source=../App/log.db"
    }
  }
}
```

## Personal settings

`.execute-sql.json.user` overrides each key of the connections with the same name, and can add connections.

`.execute-sql.json`:

```json
{
  "connections": {
    "dev": {
      "provider": "mysql",
      "connectionString": "Server=localhost;Database=sample;User ID=app;Password=${env:SAMPLE_DB_PASSWORD}"
    }
  }
}
```

`.execute-sql.json.user`:

```json
{
  "connections": {
    "dev": {
      "connectionString": "Server=localhost;Database=sample;User ID=me;Password=\"pass;word\""
    },
    "my-local": {
      "provider": "sqlite",
      "connectionString": "Data Source=C:/Work/my.db"
    }
  },
  "selectedConnection": "my-local"
}
```

Enclose a value that contains `;` in double quotes (`\"` in JSON).

## Showing more rows

```json
{
  "connections": {
    "local": {
      "provider": "sqlite",
      "connectionString": "Data Source=App/app.db"
    }
  },
  "maxRows": 10000,
  "commandTimeout": 60
}
```

`maxRows` and `maxCellLength` are used only in Visual Studio. On the command line, use `--max-rows`.
