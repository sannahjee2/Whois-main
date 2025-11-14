USE WhoisDB;
Go
USE WhoisDB;
GO

-- View ALL users with complete details in a grid
SELECT 
    u.LoginID,
    u.UserID,
    u.Surname,
    u.Forenames,
    t.TitleName,
    l.LocationName,
    ph.PhoneNumber,
    e.EmailAddress
FROM Users u
LEFT JOIN Titles t ON u.TitleID = t.TitleID
LEFT JOIN Locations l ON u.LocationID = l.LocationID
LEFT JOIN Phones ph ON u.LoginID = ph.LoginID
LEFT JOIN Emails e ON u.LoginID = e.LoginID
ORDER BY u.LoginID;
GO