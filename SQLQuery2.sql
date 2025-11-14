USE WhoisDB;
GO

-- NOW add foreign keys after all data is inserted
ALTER TABLE Users ADD CONSTRAINT FK_Users_Titles 
    FOREIGN KEY (TitleID) REFERENCES Titles(TitleID);

ALTER TABLE Users ADD CONSTRAINT FK_Users_Positions 
    FOREIGN KEY (PositionID) REFERENCES Positions(PositionID);

ALTER TABLE Users ADD CONSTRAINT FK_Users_Locations 
    FOREIGN KEY (LocationID) REFERENCES Locations(LocationID);

ALTER TABLE Phones ADD CONSTRAINT FK_Phones_Users 
    FOREIGN KEY (LoginID) REFERENCES Users(LoginID);

ALTER TABLE Emails ADD CONSTRAINT FK_Emails_Users 
    FOREIGN KEY (LoginID) REFERENCES Users(LoginID);
GO

PRINT 'Test data populated successfully - 11 users, 11 phones, 11 emails';
PRINT 'Foreign keys added after data insertion';