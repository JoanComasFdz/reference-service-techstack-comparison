package com.joancomasfdz.performancetest;

import static com.joancomasfdz.performancetest.jooq.Tables.JAVA25SPRINGBOOTGRAALJOOQ_INSTRUMENT_STATUS;

import com.joancomasfdz.performancetest.jooq.tables.Java25springbootgraaljooqInstrumentStatus;
import org.jooq.DSLContext;
import org.jooq.Records;
import org.springframework.stereotype.Repository;

import java.time.Instant;

/**
 * Reads and writes instrument status records with jOOQ, through the table class its code generator
 * builds from {@code schema.sql}.
 */
@Repository
public class InstrumentStatusRepository {

    private static final Java25springbootgraaljooqInstrumentStatus STATUS = JAVA25SPRINGBOOTGRAALJOOQ_INSTRUMENT_STATUS;

    private final DSLContext dsl;

    /**
     * Constructs a new InstrumentStatusRepository.
     *
     * @param dsl the jOOQ context Spring Boot configures on the application's data source
     */
    public InstrumentStatusRepository(DSLContext dsl) {
        this.dsl = dsl;
    }

    /**
     * Stores one instrument status change.
     *
     * @param deviceId the unique identifier of the device
     * @param previousStatus the status before the change
     * @param currentStatus the status after the change
     * @param timestamp the time when the status change was stored
     * @return the generated id of the stored row
     */
    public Integer insert(String deviceId, String previousStatus, String currentStatus, Instant timestamp) {
        return dsl.insertInto(STATUS, STATUS.DEVICE_ID, STATUS.PREVIOUS_STATUS, STATUS.CURRENT_STATUS, STATUS.TIMESTAMP)
                .values(deviceId, previousStatus, currentStatus, timestamp)
                .returningResult(STATUS.ID)
                .fetchSingle(STATUS.ID);
    }

    /**
     * Finds the most recent instrument status record based on timestamp.
     *
     * @return the latest instrument status record, or null if no records exist
     */
    public InstrumentStatus findLatest() {
        return dsl.select(STATUS.ID, STATUS.DEVICE_ID, STATUS.PREVIOUS_STATUS, STATUS.CURRENT_STATUS, STATUS.TIMESTAMP)
                .from(STATUS)
                .orderBy(STATUS.TIMESTAMP.desc())
                .limit(1)
                .fetchOne(Records.mapping(InstrumentStatus::new));
    }
}
