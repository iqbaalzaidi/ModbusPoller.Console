CREATE TABLE IF NOT EXISTS ModbusConfigs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    IpAddress TEXT NOT NULL,
    Port INTEGER NOT NULL DEFAULT 502,
    SlaveId INTEGER NOT NULL,
    RegisterAddress INTEGER NOT NULL,
    DataType TEXT NOT NULL,
    Description TEXT
);

INSERT INTO ModbusConfigs (IpAddress, Port, SlaveId, RegisterAddress, DataType, Description)
VALUES ('192.168.1.10', 502, 1, 40001, 'Float', 'Example temperature sensor');
