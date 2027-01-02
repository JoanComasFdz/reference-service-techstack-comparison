package com.joancomasfdz.performancetest;

import org.jooq.DataType;
import org.springframework.aot.hint.RuntimeHints;
import org.springframework.aot.hint.RuntimeHintsRegistrar;
import org.springframework.context.annotation.Configuration;
import org.springframework.context.annotation.ImportRuntimeHints;

import java.lang.reflect.Field;
import java.lang.reflect.Modifier;
import java.util.List;

/**
 * GraalVM Native Image runtime hints for jOOQ.
 *
 * <p>When jOOQ initializes its built-in data types ({@code SQLDataType} and each dialect's), it also registers the
 * array type of each one, through {@code Class.arrayType()}. In a native executable that returns {@code null} for an
 * array class the image doesn't include, and jOOQ's type registry then fails with a {@code NullPointerException}.
 * These hints include the array class of every built-in data type's Java type.</p>
 */
@Configuration
@ImportRuntimeHints(NativeHintsConfig.JooqArrayTypeHints.class)
public class NativeHintsConfig {

    /**
     * The classes whose public static fields are jOOQ's built-in data types, as {@code SQLDataType} loads them.
     */
    private static final List<String> DATA_TYPE_CLASSES = List.of(
            "org.jooq.impl.SQLDataType",
            "org.jooq.impl.SQLDataTypes$ClickHouseDataType",
            "org.jooq.impl.SQLDataTypes$DuckDBDataType",
            "org.jooq.impl.SQLDataTypes$TrinoDataType",
            "org.jooq.util.cubrid.CUBRIDDataType",
            "org.jooq.util.derby.DerbyDataType",
            "org.jooq.util.firebird.FirebirdDataType",
            "org.jooq.util.h2.H2DataType",
            "org.jooq.util.hsqldb.HSQLDBDataType",
            "org.jooq.util.ignite.IgniteDataType",
            "org.jooq.util.mariadb.MariaDBDataType",
            "org.jooq.util.mysql.MySQLDataType",
            "org.jooq.util.postgres.PostgresDataType",
            "org.jooq.util.sqlite.SQLiteDataType",
            "org.jooq.util.yugabytedb.YugabyteDBDataType"
    );

    /**
     * Registers the array class of every built-in data type's Java type. Runs on the JVM during Spring's AOT
     * processing, where the data types can be read.
     */
    static class JooqArrayTypeHints implements RuntimeHintsRegistrar {

        @Override
        public void registerHints(RuntimeHints hints, ClassLoader classLoader) {
            for (String className : DATA_TYPE_CLASSES) {
                registerArrayTypes(hints, loadClass(className, classLoader));
            }
        }

        private static void registerArrayTypes(RuntimeHints hints, Class<?> dataTypes) {
            for (Field field : dataTypes.getDeclaredFields()) {
                if (!Modifier.isStatic(field.getModifiers()) || !DataType.class.isAssignableFrom(field.getType())) {
                    continue;
                }
                Class<?> javaType = readDataType(field).getType();
                if (!javaType.isArray()) {
                    hints.reflection().registerType(javaType.arrayType());
                }
            }
        }

        private static Class<?> loadClass(String className, ClassLoader classLoader) {
            try {
                return Class.forName(className, true, classLoader);
            } catch (ClassNotFoundException e) {
                throw new IllegalStateException("jOOQ data type class not found: " + className, e);
            }
        }

        private static DataType<?> readDataType(Field field) {
            try {
                field.setAccessible(true);
                return (DataType<?>) field.get(null);
            } catch (IllegalAccessException e) {
                throw new IllegalStateException("Can't read jOOQ data type " + field, e);
            }
        }
    }
}
