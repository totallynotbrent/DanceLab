using System;
using System.Collections.Generic;
using UnityEngine;

namespace DanceLab.Runtime
{
    /// <summary>
    /// Resolves the body prefab a character wears for a given dress, using the
    /// install's master database. A character owned dress names its own costume
    /// body folder, a shared dress names a parameterised folder that varies with
    /// the character's height, shape and bust.
    /// </summary>
    public static class CostumeResolver
    {
        /// <summary>One resolved body: the bundle to load and the prefab inside it.</summary>
        public struct BodyChoice
        {
            /// <summary>The full bundle name of the body prefab.</summary>
            public string bundle;

            /// <summary>The prefab name inside that bundle.</summary>
            public string prefab;

            /// <summary>The folder the body lives in, which names its textures.</summary>
            public string folder;
        }

        /// <summary>A dress row from the install, reduced to the fields that matter here.</summary>
        public struct DressInfo
        {
            /// <summary>The owning character, or zero when the dress is shared.</summary>
            public int charaId;

            /// <summary>The body type folder the dress belongs to.</summary>
            public int bodyType;

            /// <summary>The body subtype folder suffix.</summary>
            public int bodySub;

            /// <summary>The dress colour the game paints the costume with.</summary>
            public string colorMain;
        }

        /// <summary>Reads one dress row, or null when the id is unknown.</summary>
        public static DressInfo? Dress(GameMasterDb.Reader db, int dressId)
        {
            if (db == null)
            {
                return null;
            }

            var rows = db.Query(
                $"SELECT chara_id, body_type, body_type_sub, dress_color_main FROM dress_data WHERE id = {dressId}");
            if (rows.Count == 0)
            {
                return null;
            }

            var row = rows[0];
            return new DressInfo
            {
                charaId = (int)row.GetInt(0),
                bodyType = (int)row.GetInt(1),
                bodySub = (int)row.GetInt(2),
                colorMain = row.GetText(3)
            };
        }

        /// <summary>The body folder a character owned dress names.</summary>
        public static string CharacterOwnedFolder(int dressCharaId, int bodySub)
        {
            return $"3d/chara/body/bdy{dressCharaId}_{bodySub:d2}";
        }

        /// <summary>The body folder a shared dress names.</summary>
        public static string SharedFolder(int bodyType, int bodySub)
        {
            return $"3d/chara/body/bdy{bodyType:d4}_{bodySub:d2}";
        }

        /// <summary>
        /// Resolves the body prefab for one performer. A character owned dress gives
        /// one plain prefab, a shared dress gives a parameterised prefab whose last
        /// three fields are the character's height, shape and bust.
        /// </summary>
        public static BodyChoice? Resolve(
            GameMasterDb.Reader db, GameMetaReader.MetaDb meta, int charaId, int dressId)
        {
            var dress = Dress(db, dressId);
            if (dress == null)
            {
                return null;
            }

            if (dress.Value.charaId != 0)
            {
                // character specific dress: one folder and one prefab, both named by the ids.
                var folder = CharacterOwnedFolder(dress.Value.charaId, dress.Value.bodySub);
                var prefab = $"pfb_bdy{dress.Value.charaId}_{dress.Value.bodySub:d2}";
                return new BodyChoice
                {
                    bundle = $"{folder}/{prefab}",
                    prefab = prefab,
                    folder = folder
                };
            }

            // shared dress: the variant slot is a disk fact, so the meta database decides.
            var charaRows = db.Query($"SELECT height, shape, bust FROM chara_data WHERE id = {charaId}");
            if (charaRows.Count == 0)
            {
                return null;
            }

            var chara = charaRows[0];
            var height = (int)chara.GetInt(0);
            var shape = (int)chara.GetInt(1);
            var bust = (int)chara.GetInt(2);
            var sharedFolder = SharedFolder(dress.Value.bodyType, dress.Value.bodySub);

            for (var variant = 0; variant < 4; variant++)
            {
                var prefab = $"pfb_bdy{dress.Value.bodyType:d4}_{dress.Value.bodySub:d2}_{variant:d2}_{height}_{shape}_{bust}";
                var full = $"{sharedFolder}/{prefab}";
                if (meta.Lookup(full) != null || meta.Lookup(full.ToUpperInvariant()) != null)
                {
                    return new BodyChoice
                    {
                        bundle = full,
                        prefab = prefab,
                        folder = sharedFolder
                    };
                }
            }

            return null;
        }

        /// <summary>
        /// Picks the character's own race costume when the install carries one, so
        /// every performer shares the same outfit style while keeping their colour.
        /// Falls back to the concert's dress when no race row exists.
        /// </summary>
        public static int RaceDressFor(GameMasterDb.Reader db, int charaId, int fallbackDressId)
        {
            if (db == null)
            {
                return fallbackDressId;
            }

            var rows = db.Query(
                $"SELECT id FROM dress_data WHERE chara_id = {charaId} AND use_race = 1 ORDER BY id");
            if (rows.Count == 0)
            {
                return fallbackDressId;
            }

            return (int)rows[0].GetInt(0);
        }
    }
}
