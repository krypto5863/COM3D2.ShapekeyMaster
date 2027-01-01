﻿using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ShapeKeyMaster
{
	[Flags]
	internal enum DisableWhenEquipped
	{
		Wear = 1,
		Skirt = 2,
		OnePiece = 4,
		SwimSuit = 8,
		Underwear = 16,
		Bra = 32,
		Stockings = 64,
		Shoes = 128,
		Headset = 256,
		Hat = 512,
		Glove = 1024,
		Arm = 2048,
		Back = 4096
	}

	internal class SlotChecker
	{
		public static readonly Dictionary<DisableWhenEquipped, TBody.SlotID> SlotToSlotList = new Dictionary<DisableWhenEquipped, TBody.SlotID>
		{
			//Why do you parse the enum?? Because it's way more update proof as the enum number won't slide if they add or subtract values.
			{ DisableWhenEquipped.Wear,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"wear") },
			{ DisableWhenEquipped.Skirt,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"skirt") },
			{ DisableWhenEquipped.OnePiece,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"onepiece") },
			{ DisableWhenEquipped.SwimSuit,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"mizugi") },
			{ DisableWhenEquipped.Underwear,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"panz") },
			{ DisableWhenEquipped.Bra,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"bra") },
			{ DisableWhenEquipped.Stockings,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"stkg") },
			{ DisableWhenEquipped.Shoes,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"shoes") },
			{ DisableWhenEquipped.Headset,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"headset") },
			{ DisableWhenEquipped.Hat,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"accHat") },
			{ DisableWhenEquipped.Glove,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"glove") },
			{ DisableWhenEquipped.Arm,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"accUde") },
			{ DisableWhenEquipped.Back,(TBody.SlotID)Enum.Parse(typeof(TBody.SlotID),"accSenaka") }
		};

		// FetchGoSlot uses reflection and creates a parent list in COM3D2.5. Share it
		// across all rules in this blend, then read the current outfit on the next call.
		internal static bool CheckIfSlotDisableApplies(ShapeKeyEntry entry, Maid maid, ref List<TBodySkin> skins)
		{
			var body = maid.body0;
			bool whenAll = entry.WhenAll;
			// Any succeeds on the first visible match. All fails on the first hidden match.
			bool earlyResult = whenAll ? entry.DisableWhen : !entry.DisableWhen;
			var flags = entry.SlotFlags;
			if (flags != 0)
			{
				foreach (var pair in SlotToSlotList)
				{
					if ((flags & pair.Key) == 0)
						continue;

					var slot = pair.Value;
					if (body.GetMask(slot) == whenAll || !body.GetSlotLoaded(slot))
						continue;

					if (entry.IgnoreCategoriesWithShapekey)
					{
						if (skins == null)
							skins = body.FetchGoSlot();
						if (ContainsKey(skins, slot.ToString(), entry.ShapeKey))
							continue;
					}

					return earlyResult;
				}
			}

			var menus = entry.MenuFileConditionals;
			if (menus == null || menus.Count == 0)
				return !earlyResult;

			if (skins == null)
				skins = body.FetchGoSlot();
			// The editor mutates the dictionary in place, including during playback.
			if (entry.MenuPatterns == null || entry.MenuPatterns.Length != menus.Count)
				entry.MenuPatterns = new MenuPattern[menus.Count];

			int index = 0;
			foreach (var menu in menus.Values)
			{
				var pattern = entry.MenuPatterns[index];
				if (pattern == null || pattern.Source != menu)
					entry.MenuPatterns[index] = pattern = new MenuPattern(menu);
				index++;

				if (pattern.Matches(body, skins, whenAll) != whenAll)
					return earlyResult;
			}

			return !earlyResult;
		}

		private static bool ContainsKey(List<TBodySkin> skins, string category, string key)
		{
			for (int i = 0; i < skins.Count; i++)
			{
				var skin = skins[i];
				if (skin?.Category == category && skin.morph?.hash?.ContainsKey(key) == true)
					return true;
			}
			return false;
		}
	}

	// Cache only the filename comparison. Visibility and loaded state belong to each maid.
	internal sealed class MenuPattern
	{
		internal readonly string Source;
		private readonly Regex regex;
		private readonly Dictionary<string, bool> matches = new Dictionary<string, bool>(StringComparer.Ordinal);

		internal MenuPattern(string source)
		{
			Source = source;
			string pattern = Regex.Escape(source);
			if (source.Contains("*"))
				pattern = "^" + pattern.Replace("\\*", ".*") + "$";
			regex = new Regex(pattern, RegexOptions.IgnoreCase);
		}

		internal bool Matches(TBody body, List<TBodySkin> skins, bool requireAll)
		{
			bool found = false;
			for (int i = 0; i < skins.Count; i++)
			{
				var skin = skins[i];
				var fileName = skin?.m_mp?.strFileName;
				if (fileName == null)
					continue;

				if (!matches.TryGetValue(fileName, out var match))
				{
					// Bound memory across long sessions with many outfit changes.
					if (matches.Count >= 256)
						matches.Clear();
					match = regex.IsMatch(fileName);
					matches.Add(fileName, match);
				}
				if (!match)
					continue;

				found = true;
				bool visible = body.GetMask(skin.SlotId);
				if (visible != requireAll)
					return visible;
			}

			// All requires at least one hit for each menu expression.
			return requireAll && found;
		}
	}
}