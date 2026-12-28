namespace PgmStudio.Migrations;

/// <summary>The tables the library's houses were stored in until M0156.</summary>
internal static class OldHouseTables
{
    /// <summary>The tables, each before those that name it.</summary>
    internal const string Create = """
        CREATE TABLE roof_style (
            id BIGINT NOT NULL AUTO_INCREMENT, name VARCHAR(255) NOT NULL DEFAULT '', form VARCHAR(16) NOT NULL DEFAULT 'gable',
            pitch INT NOT NULL DEFAULT 1, overhang INT NOT NULL DEFAULT 1, roof_hole TINYINT(1) NOT NULL DEFAULT 0,
            ridge_cap TINYINT(1) NOT NULL DEFAULT 0, created_at DATETIME NOT NULL, roof_slab INT NOT NULL DEFAULT -1,
            roof_slab_data INT NOT NULL DEFAULT 0, roof_stair INT NOT NULL DEFAULT -1, seed_key VARCHAR(191), owner_uuid VARCHAR(36),
            PRIMARY KEY (id), UNIQUE KEY ux_roof_style_name (name), UNIQUE KEY ux_roof_style_seed_key (seed_key)
        ) DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
        CREATE TABLE storey_style (
            id BIGINT NOT NULL AUTO_INCREMENT, name VARCHAR(255) NOT NULL DEFAULT '', clear INT NOT NULL DEFAULT 3,
            border_width INT NOT NULL DEFAULT 1, inlay_inset INT NOT NULL DEFAULT 2, window_form VARCHAR(16) NOT NULL DEFAULT 'none',
            window_block INT NOT NULL DEFAULT 102, window_data INT NOT NULL DEFAULT 0, window_sill INT NOT NULL DEFAULT 2,
            window_width INT NOT NULL DEFAULT 2, window_height INT NOT NULL DEFAULT 2, window_spacing INT NOT NULL DEFAULT 3,
            created_at DATETIME NOT NULL, window_host_block INT NOT NULL DEFAULT -1, window_host_data INT NOT NULL DEFAULT 0,
            seed_key VARCHAR(191), owner_uuid VARCHAR(36), PRIMARY KEY (id), UNIQUE KEY ux_storey_style_name (name),
            UNIQUE KEY ux_storey_style_seed_key (seed_key)
        ) DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
        CREATE TABLE porch_style (
            id BIGINT NOT NULL AUTO_INCREMENT, name VARCHAR(255) NOT NULL DEFAULT '', depth INT NOT NULL DEFAULT 2, inset INT NOT NULL DEFAULT 0,
            edge VARCHAR(16) NOT NULL DEFAULT 'front', roof_form VARCHAR(16) NOT NULL DEFAULT 'gable', rail_block INT NOT NULL DEFAULT 85,
            created_at DATETIME NOT NULL, seed_key VARCHAR(191), owner_uuid VARCHAR(36), PRIMARY KEY (id), UNIQUE KEY ux_porch_style_name (name),
            UNIQUE KEY ux_porch_style_seed_key (seed_key)
        ) DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
        CREATE TABLE room_style (
            id BIGINT NOT NULL AUTO_INCREMENT, name VARCHAR(255) NOT NULL DEFAULT '', floor_depth INT NOT NULL DEFAULT 1,
            wall_height INT NOT NULL DEFAULT 7, roof_hole TINYINT(1) NOT NULL DEFAULT 1, door VARCHAR(32) NOT NULL DEFAULT 'stained-glass-pane',
            door_height INT NOT NULL DEFAULT 3, created_at DATETIME NOT NULL, roof_form VARCHAR(16) NOT NULL DEFAULT 'flat',
            pitch INT NOT NULL DEFAULT 1, overhang INT NOT NULL DEFAULT 0, ridge_cap TINYINT(1) NOT NULL DEFAULT 0,
            border_width INT NOT NULL DEFAULT 1, inlay_inset INT NOT NULL DEFAULT 2, window_form VARCHAR(16) NOT NULL DEFAULT 'none',
            window_block INT NOT NULL DEFAULT 102, window_data INT NOT NULL DEFAULT 0, window_sill INT NOT NULL DEFAULT 2,
            window_width INT NOT NULL DEFAULT 2, window_height INT NOT NULL DEFAULT 2, window_spacing INT NOT NULL DEFAULT 3,
            porch_depth INT NOT NULL DEFAULT 0, porch_inset INT NOT NULL DEFAULT 0, porch_edge VARCHAR(16) NOT NULL DEFAULT 'front',
            porch_roof VARCHAR(16) NOT NULL DEFAULT 'gable', porch_rail_block INT NOT NULL DEFAULT 85, storey_count INT NOT NULL DEFAULT 1,
            storey_clear INT NOT NULL DEFAULT 0, roof_style_id BIGINT, porch_style_id BIGINT, beam_block INT NOT NULL DEFAULT -1,
            beam_data INT NOT NULL DEFAULT 0, beam_reach INT NOT NULL DEFAULT 1, roof_slab INT NOT NULL DEFAULT -1,
            roof_slab_data INT NOT NULL DEFAULT 0, gable_window_form VARCHAR(16) NOT NULL DEFAULT 'none',
            gable_window_block INT NOT NULL DEFAULT 102, gable_window_data INT NOT NULL DEFAULT 0, gable_window_sill INT NOT NULL DEFAULT 1,
            gable_window_width INT NOT NULL DEFAULT 1, gable_window_height INT NOT NULL DEFAULT 1,
            door_head_form VARCHAR(16) NOT NULL DEFAULT 'none', door_head_block INT NOT NULL DEFAULT 53,
            door_head_fill VARCHAR(16) NOT NULL DEFAULT 'upperSlab', door_head_fill_block INT NOT NULL DEFAULT 126,
            door_head_fill_data INT NOT NULL DEFAULT 0, window_host_block INT NOT NULL DEFAULT -1, window_host_data INT NOT NULL DEFAULT 0,
            door_width INT, roof_stair INT NOT NULL DEFAULT -1, front VARCHAR(8) NOT NULL DEFAULT 'front', seed_key VARCHAR(191),
            owner_uuid VARCHAR(36), footprint VARCHAR(8) NOT NULL DEFAULT '8x8', paint LONGTEXT, PRIMARY KEY (id),
            UNIQUE KEY ux_room_style_name (name), UNIQUE KEY ux_room_style_seed_key (seed_key), KEY fk_room_style_roof (roof_style_id),
            KEY fk_room_style_porch (porch_style_id), CONSTRAINT fk_room_style_porch FOREIGN KEY (porch_style_id) REFERENCES porch_style (id),
            CONSTRAINT fk_room_style_roof FOREIGN KEY (roof_style_id) REFERENCES roof_style (id)
        ) DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
        CREATE TABLE roof_style_band (
            id BIGINT NOT NULL AUTO_INCREMENT, roof_style_id BIGINT NOT NULL, part VARCHAR(16) NOT NULL, ordinal INT NOT NULL, style_id BIGINT,
            thickness INT NOT NULL DEFAULT 1, block_id INT, block_data INT NOT NULL DEFAULT 0, block_laid TINYINT(1) NOT NULL DEFAULT 0,
            PRIMARY KEY (id), UNIQUE KEY ux_roof_style_band (roof_style_id,part,ordinal), KEY ix_roof_style_band_style (style_id),
            CONSTRAINT fk_roof_style_course_owner FOREIGN KEY (roof_style_id) REFERENCES roof_style (id) ON DELETE CASCADE,
            CONSTRAINT fk_roof_style_course_style FOREIGN KEY (style_id) REFERENCES style (id)
        ) DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
        CREATE TABLE storey_style_band (
            id BIGINT NOT NULL AUTO_INCREMENT, storey_style_id BIGINT NOT NULL, part VARCHAR(16) NOT NULL, ordinal INT NOT NULL, style_id BIGINT,
            thickness INT NOT NULL DEFAULT 1, block_id INT, block_data INT NOT NULL DEFAULT 0, block_laid TINYINT(1) NOT NULL DEFAULT 0,
            PRIMARY KEY (id), UNIQUE KEY ux_storey_style_band (storey_style_id,part,ordinal), KEY ix_storey_style_band_style (style_id),
            CONSTRAINT fk_storey_style_course_owner FOREIGN KEY (storey_style_id) REFERENCES storey_style (id) ON DELETE CASCADE,
            CONSTRAINT fk_storey_style_course_style FOREIGN KEY (style_id) REFERENCES style (id)
        ) DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
        CREATE TABLE room_style_band (
            id BIGINT NOT NULL AUTO_INCREMENT, room_style_id BIGINT NOT NULL, part VARCHAR(16) NOT NULL, ordinal INT NOT NULL, style_id BIGINT,
            thickness INT NOT NULL DEFAULT 1, block_id INT, block_data INT NOT NULL DEFAULT 0, block_laid TINYINT(1) NOT NULL DEFAULT 0,
            PRIMARY KEY (id), UNIQUE KEY ux_room_style_band (room_style_id,part,ordinal), KEY ix_room_style_band_style (style_id),
            CONSTRAINT fk_room_course_style FOREIGN KEY (style_id) REFERENCES style (id),
            CONSTRAINT fk_room_course_style_owner FOREIGN KEY (room_style_id) REFERENCES room_style (id) ON DELETE CASCADE
        ) DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
        CREATE TABLE room_style_storey (
            id BIGINT NOT NULL AUTO_INCREMENT, room_style_id BIGINT NOT NULL, ordinal INT NOT NULL, storey_style_id BIGINT NOT NULL,
            clear INT NOT NULL DEFAULT 0, PRIMARY KEY (id), UNIQUE KEY ux_room_style_storey (room_style_id,ordinal),
            KEY ix_room_style_storey_style (storey_style_id),
            CONSTRAINT fk_room_storey_owner FOREIGN KEY (room_style_id) REFERENCES room_style (id) ON DELETE CASCADE,
            CONSTRAINT fk_room_storey_style FOREIGN KEY (storey_style_id) REFERENCES storey_style (id)
        ) DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
        """;
}
