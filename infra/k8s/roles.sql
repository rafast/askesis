-- Runs once, when the database is created. Two roles besides the administrator:
--   askesis_migrator   owns the database and is the only one that creates and changes tables
--   askesis_host       reads and writes rows
\getenv migrator_password MIGRATOR_PASSWORD
\getenv host_password HOST_PASSWORD

CREATE ROLE askesis_migrator LOGIN PASSWORD :'migrator_password';
CREATE ROLE askesis_host LOGIN PASSWORD :'host_password';

ALTER DATABASE askesis OWNER TO askesis_migrator;
REVOKE ALL ON DATABASE askesis FROM PUBLIC;
GRANT CONNECT ON DATABASE askesis TO askesis_host;

-- Applies to whatever the migrations create from now on, so a new module needs nothing here.
ALTER DEFAULT PRIVILEGES FOR ROLE askesis_migrator GRANT USAGE ON SCHEMAS TO askesis_host;
ALTER DEFAULT PRIVILEGES FOR ROLE askesis_migrator GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO askesis_host;
ALTER DEFAULT PRIVILEGES FOR ROLE askesis_migrator GRANT USAGE ON SEQUENCES TO askesis_host;
