-- Релизная схема БД: структура и обязательные справочники.
-- Учётные записи и заявки НЕ создаются.

PRAGMA foreign_keys = ON;

DROP TABLE IF EXISTS REQUEST;
DROP TABLE IF EXISTS EMPLOYEE;
DROP TABLE IF EXISTS ADMIN;
DROP TABLE IF EXISTS SPECIALIST;
DROP TABLE IF EXISTS EQUIPMENT_TYPE;
DROP TABLE IF EXISTS STATUS;

CREATE TABLE EMPLOYEE (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    full_name   TEXT NOT NULL,
    position    TEXT,
    department  TEXT,
    login       TEXT NOT NULL UNIQUE,
    password    TEXT NOT NULL,
    is_active   INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1)),
    created_at  TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE ADMIN (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    full_name   TEXT NOT NULL,
    login       TEXT NOT NULL UNIQUE,
    password    TEXT NOT NULL,
    created_at  TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE SPECIALIST (
    id              INTEGER PRIMARY KEY AUTOINCREMENT,
    full_name       TEXT NOT NULL,
    specialization  TEXT,
    login           TEXT NOT NULL UNIQUE,
    password        TEXT NOT NULL,
    is_active       INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1)),
    created_at      TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE EQUIPMENT_TYPE (
    id           INTEGER PRIMARY KEY AUTOINCREMENT,
    name         TEXT NOT NULL UNIQUE,
    description  TEXT
);

CREATE TABLE STATUS (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    name        TEXT NOT NULL UNIQUE,
    sort_order  INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE REQUEST (
    id                   INTEGER PRIMARY KEY AUTOINCREMENT,
    employee_id          INTEGER NOT NULL REFERENCES EMPLOYEE (id) ON DELETE RESTRICT,
    specialist_id        INTEGER REFERENCES SPECIALIST (id) ON DELETE SET NULL,
    equipment_type_id    INTEGER NOT NULL REFERENCES EQUIPMENT_TYPE (id) ON DELETE RESTRICT,
    status_id            INTEGER NOT NULL REFERENCES STATUS (id) ON DELETE RESTRICT,
    problem_description  TEXT NOT NULL,
    created_at           TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at           TEXT,
    completed_at         TEXT
);

CREATE INDEX idx_request_employee ON REQUEST (employee_id);
CREATE INDEX idx_request_specialist ON REQUEST (specialist_id);
CREATE INDEX idx_request_status ON REQUEST (status_id);

-- Обязательный справочник статусов
INSERT INTO STATUS (name, sort_order) VALUES
    ('Новая', 1),
    ('В работе', 2),
    ('Выполнена', 3);

-- Обязательный справочник типов оборудования
INSERT INTO EQUIPMENT_TYPE (name, description) VALUES
    ('ПК', 'Персональный компьютер'),
    ('Принтер', 'Лазерный или струйный принтер'),
    ('Сканер', 'Планшетный сканер'),
    ('МФУ', 'Многофункциональное устройство');
