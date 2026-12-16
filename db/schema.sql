-- Mini Trading Platform - SQLite Database Schema
-- Matches Entity Framework Core TradingDbContext (Trades table)

CREATE TABLE IF NOT EXISTS Trades (
    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
    TradeId         TEXT NOT NULL UNIQUE,
    Symbol          TEXT NOT NULL,
    Side            TEXT NOT NULL CHECK (Side IN ('Buy', 'Sell')),
    Quantity        DECIMAL(18, 6) NOT NULL CHECK (Quantity > 0),
    Price           DECIMAL(18, 6) NOT NULL,
    Timestamp       TEXT NOT NULL,
    Status          TEXT NOT NULL CHECK (Status IN ('Filled', 'Rejected')),
    RejectionReason TEXT NULL
);

CREATE INDEX IF NOT EXISTS IX_Trades_Symbol ON Trades (Symbol);
CREATE INDEX IF NOT EXISTS IX_Trades_Timestamp ON Trades (Timestamp DESC);
