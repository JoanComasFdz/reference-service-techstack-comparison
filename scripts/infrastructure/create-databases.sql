-- One database per service. Idempotent: creates only the databases that don't exist yet, so it is safe to run
-- repeatedly (run-all-tests.sh runs it on every run). PostgreSQL has no CREATE DATABASE IF NOT EXISTS: each SELECT
-- yields the CREATE DATABASE statement only when the database is missing, and psql's \gexec runs what it yields.

SELECT 'CREATE DATABASE dotnet9_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet9_db')\gexec

SELECT 'CREATE DATABASE dotnet9aot_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet9aot_db')\gexec

SELECT 'CREATE DATABASE dotnet9dapper_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet9dapper_db')\gexec

SELECT 'CREATE DATABASE dotnet9aotdapper_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet9aotdapper_db')\gexec

SELECT 'CREATE DATABASE dotnet10_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet10_db')\gexec

SELECT 'CREATE DATABASE dotnet10aot_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet10aot_db')\gexec

SELECT 'CREATE DATABASE dotnet10dapper_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet10dapper_db')\gexec

SELECT 'CREATE DATABASE dotnet10aotdapper_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet10aotdapper_db')\gexec

SELECT 'CREATE DATABASE dotnet11_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet11_db')\gexec

SELECT 'CREATE DATABASE dotnet11aot_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet11aot_db')\gexec

SELECT 'CREATE DATABASE dotnet11dapper_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet11dapper_db')\gexec

SELECT 'CREATE DATABASE dotnet11aotdapper_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet11aotdapper_db')\gexec

SELECT 'CREATE DATABASE dotnet8_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet8_db')\gexec

SELECT 'CREATE DATABASE dotnet8aot_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet8aot_db')\gexec

SELECT 'CREATE DATABASE dotnet8dapper_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet8dapper_db')\gexec

SELECT 'CREATE DATABASE dotnet8aotdapper_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet8aotdapper_db')\gexec

SELECT 'CREATE DATABASE dotnet7_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet7_db')\gexec

SELECT 'CREATE DATABASE dotnet7dapper_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'dotnet7dapper_db')\gexec

SELECT 'CREATE DATABASE python_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'python_db')\gexec

SELECT 'CREATE DATABASE rust_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'rust_db')\gexec

SELECT 'CREATE DATABASE go_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'go_db')\gexec

SELECT 'CREATE DATABASE bun_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'bun_db')\gexec

SELECT 'CREATE DATABASE java21springboot_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'java21springboot_db')\gexec

SELECT 'CREATE DATABASE java21springbootgraal_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'java21springbootgraal_db')\gexec

SELECT 'CREATE DATABASE java21springbootjooq_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'java21springbootjooq_db')\gexec

SELECT 'CREATE DATABASE java21springbootgraaljooq_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'java21springbootgraaljooq_db')\gexec

SELECT 'CREATE DATABASE java21quarkus_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'java21quarkus_db')\gexec

SELECT 'CREATE DATABASE java25springboot_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'java25springboot_db')\gexec

SELECT 'CREATE DATABASE java25springbootgraal_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'java25springbootgraal_db')\gexec

SELECT 'CREATE DATABASE java25springbootjooq_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'java25springbootjooq_db')\gexec

SELECT 'CREATE DATABASE java25springbootgraaljooq_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'java25springbootgraaljooq_db')\gexec

SELECT 'CREATE DATABASE java25quarkus_db'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'java25quarkus_db')\gexec
