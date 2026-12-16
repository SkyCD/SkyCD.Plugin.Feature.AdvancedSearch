# SkyCD Advanced Search

Advanced Search adds a modeless Advanced Find window to SkyCD 3.0.4 and later. Its filters cover
catalog paths, sizes, statuses, stored metadata and custom properties. It also supports filtering
by duplicate or unique file hashes.

Click a result to select it in SkyCD’s Contents view while keeping the search window open. The
last search refreshes while the window is open so matches follow additions, renames and deletions.

Install and enable the plugin in SkyCD, then choose **Edit > Advanced find**. Use **Find** for
the built-in quick filter.

Build with the .NET 10 SDK using `dotnet build SkyCD.slnx --configuration Release`.
Restore requires read access to SkyCD's GitHub Packages feed.
