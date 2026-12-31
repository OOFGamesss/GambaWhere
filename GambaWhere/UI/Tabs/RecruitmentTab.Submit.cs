using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GambaWhere.Config;
using GambaWhere.Models;
using GambaWhere.Utility;

namespace GambaWhere.UI.Tabs;

internal sealed partial class RecruitmentTab
{
    private bool ValidateForm(out string error)
    {
        error = string.Empty;

        if (!_isVenue && string.IsNullOrWhiteSpace(_playerInfo.GetCharacterName()))
        {
            error = "You must be logged in to create a host post.";
            return false;
        }

        if (_isVenue && string.IsNullOrWhiteSpace(_formVenueName))
        {
            error = "Please select a venue.";
            return false;
        }

        if (_formDescription.Length > 255)
        {
            error = "Description must be 255 characters or fewer.";
            return false;
        }

        if (UserTextGuard.ContainsDisallowedContent(_formDescription)
            || UserTextGuard.ContainsDisallowedContent(_formDiscord))
        {
            error = "Fields must not contain URLs or HTML.";
            return false;
        }

        return true;
    }

    private void Submit()
    {
        if (!ValidateForm(out var error))
        {
            _formStatus = error;
            return;
        }

        _formStatus = null;
        _isSubmitting = true;

        if (_editingId == null)
            SubmitCreate();
        else
            SubmitEdit(_editingId);
    }

    private void SubmitCreate()
    {
        var poster = _playerInfo.GetCharacterName();
        if (string.IsNullOrWhiteSpace(poster))
        {
            _formStatus = "You must be logged in to create a post.";
            _isSubmitting = false;
            return;
        }

        var request = new PostRecruitmentRequest
        {
            PostType = _postType,
            PosterCharacter = poster,
            DataCentre = ResolveDataCentre(),
            Nsfw = NsfwOptions[_formNsfw],
            Bank = _formBank,
            Schedule = BuildSchedule(),
            Description = NullIfBlank(_formDescription),
            Games = _formGames.ToList(),
            BoosterKey = BoosterKeyForRequest(),
        };

        GambaProfile? profile = null;
        string? sentHash = null;
        if (_isVenue)
        {
            request.VenueName = _formVenueName;
        }
        else
        {
            request.Discord = NullIfBlank(_formDiscord);
            request.CompanionPlugins = _formCompanionPlugins.ToList();
            profile = GetFormProfile();
            sentHash = AttachHostProfile(request, profile);
        }

        _ = Task.Run(async () =>
        {
            var (err, created) = await _client.PostRecruitmentAsync(request);
            _isSubmitting = false;

            if (err != null || created == null)
            {
                _formStatus = err ?? "Failed to create post.";
                return;
            }

            PersistUploadedImage(profile, sentHash, created.ProfileImageUrl);

            _config.RecruitmentPosts.Add(new RecruitmentPostToken
            {
                Id = created.Id,
                PostType = _postType,
                PosterCharacter = created.PosterCharacter,
                SessionToken = created.SessionToken,
            });
            _config.Save();

            _showForm = false;
            TriggerRefresh();
        });
    }

    private void SubmitEdit(string id)
    {
        var token = MyPostTokens().GetValueOrDefault(id);
        if (string.IsNullOrEmpty(token))
        {
            _formStatus = "You can no longer edit this post on this device.";
            _isSubmitting = false;
            return;
        }

        var request = new PutRecruitmentRequest
        {
            DataCentre = ResolveDataCentre(),
            Nsfw = NsfwOptions[_formNsfw],
            Bank = _formBank,
            Schedule = BuildSchedule(),
            Description = NullIfBlank(_formDescription),
            Games = _formGames.ToList(),
            BoosterKey = BoosterKeyForRequest(),
        };

        GambaProfile? profile = null;
        string? sentHash = null;
        if (_isVenue)
        {
            request.VenueName = _formVenueName;
        }
        else
        {
            request.Discord = _formDiscord ?? string.Empty;
            request.CompanionPlugins = _formCompanionPlugins.ToList();
            profile = GetFormProfile();
            sentHash = AttachHostProfileForEdit(request, profile);
        }

        _ = Task.Run(async () =>
        {
            var (err, updated) = await _client.PutRecruitmentAsync(id, token, request);
            _isSubmitting = false;

            if (err != null || updated == null)
            {
                _formStatus = err ?? "Failed to update post.";
                return;
            }

            PersistUploadedImage(profile, sentHash, updated.ProfileImageUrl);

            _showForm = false;
            TriggerRefresh();
        });
    }

    private void DeletePost(string id)
    {
        var token = MyPostTokens().GetValueOrDefault(id);
        if (string.IsNullOrEmpty(token))
            return;

        _ = Task.Run(async () =>
        {
            var ok = await _client.DeleteRecruitmentAsync(id, token);
            if (!ok)
                return;

            _config.RecruitmentPosts.RemoveAll(p => p.Id == id);
            _config.Save();
            TriggerRefresh();
        });
    }

    private GambaProfile? GetFormProfile() =>
        _config.Profiles.FirstOrDefault(p => p.Id == _formProfileId);

    private string? AttachHostProfile(PostRecruitmentRequest request, GambaProfile? profile)
    {
        if (profile == null)
            return null;

        request.Bio = string.IsNullOrWhiteSpace(profile.Bio) ? null : profile.Bio.Trim();
        request.PreferredGames = new List<string>(profile.PreferredGames);
        request.BorderStyle = profile.BorderStyle;
        request.CardEffectStyle = profile.CardEffectStyle;

        var path = _imageService.GetProfileImagePath(profile.ImageFileName);
        if (path == null || !_imageService.TryEncodeProfileImage(path, out var b64, out var hash))
            return null;

        if (!string.IsNullOrEmpty(profile.UploadedImageUrl) && profile.UploadedImageHash == hash)
        {
            request.ProfileImageUrl = profile.UploadedImageUrl;
            return null;
        }

        request.ProfilePictureB64 = b64;
        return hash;
    }

    private string? AttachHostProfileForEdit(PutRecruitmentRequest request, GambaProfile? profile)
    {
        if (profile == null)
            return null;

        request.Bio = string.IsNullOrWhiteSpace(profile.Bio) ? null : profile.Bio.Trim();
        request.PreferredGames = new List<string>(profile.PreferredGames);
        request.BorderStyle = profile.BorderStyle;
        request.CardEffectStyle = profile.CardEffectStyle;

        var path = _imageService.GetProfileImagePath(profile.ImageFileName);
        if (path == null || !_imageService.TryEncodeProfileImage(path, out var b64, out var hash))
            return null;

        if (!string.IsNullOrEmpty(profile.UploadedImageUrl) && profile.UploadedImageHash == hash)
        {
            request.ProfileImageUrl = profile.UploadedImageUrl;
            return null;
        }

        request.ProfilePictureB64 = b64;
        return hash;
    }

    private void PersistUploadedImage(GambaProfile? profile, string? sentHash, string? issuedUrl)
    {
        if (profile == null || sentHash == null || string.IsNullOrEmpty(issuedUrl))
            return;

        profile.UploadedImageUrl = issuedUrl;
        profile.UploadedImageHash = sentHash;
        _config.Save();
    }

    private Dictionary<string, string> MyPostTokens() =>
        _config.RecruitmentPosts
            .Where(p => p.PostType == _postType)
            .GroupBy(p => p.Id)
            .ToDictionary(g => g.Key, g => g.Last().SessionToken);

    private string? BoosterKeyForRequest() =>
        string.IsNullOrWhiteSpace(_config.BoosterKey) ? null : _config.BoosterKey.Trim();

    private string ResolveDataCentre() =>
        _isVenue ? _formDataCentre : (_playerInfo.GetHomeDataCentre() ?? _formDataCentre);

    private List<RecruitmentScheduleEntry> BuildSchedule() =>
        DaysOfWeek
            .Where(d => _formSchedule[d].On)
            .Select(d =>
            {
                var ds = _formSchedule[d];
                return new RecruitmentScheduleEntry
                {
                    Day = d,
                    StartHour = ds.StartHour,
                    StartMinute = ds.StartMinute,
                    EndHour = ds.EndHour,
                    EndMinute = ds.EndMinute,
                };
            })
            .ToList();

    private static string? NullIfBlank(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
